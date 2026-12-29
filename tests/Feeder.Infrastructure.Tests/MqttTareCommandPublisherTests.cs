using System.Net;
using System.Net.Sockets;
using System.Text;
using Feeder.Infrastructure.Messaging;
using MQTTnet;
using MQTTnet.Server;
using NSubstitute;

namespace Feeder.Infrastructure.Tests;

public sealed class MqttTareCommandPublisherTests
{
    [Fact]
    public async Task Publishes_request_id_to_cmd_tare_with_client_id_feeder_commands()
    {
        await using var broker = await TestBroker.StartAsync();
        await using var publisher = new MqttTareCommandPublisher(
            new MqttBrokerOptions { Host = "127.0.0.1", Port = broker.Port });

        await publisher.PublishAsync(
            "feeder-01",
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            TestContext.Current.CancellationToken);

        var messages = await broker.WaitForAsync(1);
        var message = Assert.Single(messages);
        Assert.Equal("feeder/feeder-01/cmd/tare", message.Topic);
        Assert.Equal("feeder-commands", message.ClientId);
        Assert.Equal("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""", message.Payload);
    }

    [Fact]
    public async Task Second_publish_reuses_the_open_connection()
    {
        await using var broker = await TestBroker.StartAsync();
        await using var publisher = new MqttTareCommandPublisher(
            new MqttBrokerOptions { Host = "127.0.0.1", Port = broker.Port });

        await publisher.PublishAsync(
            "feeder-01",
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            TestContext.Current.CancellationToken);
        await publisher.PublishAsync(
            "feeder-01",
            "bbbbbbbb-cccc-dddd-eeee-ffffffffffff",
            TestContext.Current.CancellationToken);

        var messages = await broker.WaitForAsync(2);
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, item => item.Payload.Contains("bbbbbbbb-cccc-dddd-eeee-ffffffffffff"));
    }

    [Fact]
    public async Task Connect_failure_throws_when_the_broker_rejects_the_client()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(false);
        client.ConnectAsync(Arg.Any<MqttClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(new MqttClientConnectResult
            {
                ResultCode = MqttClientConnectResultCode.NotAuthorized,
                ReasonString = "denied"
            });
        await using var publisher = new MqttTareCommandPublisher(
            new MqttBrokerOptions { Host = "127.0.0.1", Port = 1883, UseTls = true },
            client,
            ownsClient: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => publisher.PublishAsync(
                "feeder-01",
                "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
                TestContext.Current.CancellationToken));
        Assert.Contains("MQTT connect failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("NotAuthorized", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_failure_throws_when_the_broker_rejects_the_message()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(true);
        client.PublishAsync(Arg.Any<MqttApplicationMessage>(), Arg.Any<CancellationToken>())
            .Returns(
                new MqttClientPublishResult(
                    packetIdentifier: null,
                    MqttClientPublishReasonCode.NotAuthorized,
                    reasonString: "denied",
                    userProperties: null));
        await using var publisher = new MqttTareCommandPublisher(
            new MqttBrokerOptions { Host = "127.0.0.1", Port = 1883 },
            client,
            ownsClient: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => publisher.PublishAsync(
                "feeder-01",
                "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
                TestContext.Current.CancellationToken));
        Assert.Contains("MQTT publish of cmd/tare failed", exception.Message, StringComparison.Ordinal);
    }

    private sealed class TestBroker : IAsyncDisposable
    {
        private readonly MqttServer _server;
        private readonly List<(string Topic, string Payload, string ClientId)> _messages = [];

        private TestBroker(MqttServer server, int port)
        {
            _server = server;
            Port = port;
        }

        public int Port { get; }

        public static async Task<TestBroker> StartAsync()
        {
            var port = GetFreePort();
            var options = new MqttServerOptionsBuilder()
                .WithDefaultEndpoint()
                .WithDefaultEndpointPort(port)
                .Build();
            var server = new MqttServerFactory().CreateMqttServer(options);
            var broker = new TestBroker(server, port);
            server.InterceptingPublishAsync += args =>
            {
                var payload = args.ApplicationMessage.ConvertPayloadToString() ?? string.Empty;
                lock (broker._messages)
                {
                    broker._messages.Add((
                        args.ApplicationMessage.Topic,
                        payload,
                        args.ClientId));
                }

                return Task.CompletedTask;
            };
            await server.StartAsync();
            return broker;
        }

        public async Task<IReadOnlyList<(string Topic, string Payload, string ClientId)>> WaitForAsync(int count)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            while (!cts.IsCancellationRequested)
            {
                lock (_messages)
                {
                    if (_messages.Count >= count)
                    {
                        return [.. _messages];
                    }
                }

                await Task.Delay(25, cts.Token);
            }

            throw new TimeoutException($"Expected {count} MQTT messages, saw {_messages.Count}.");
        }

        public async ValueTask DisposeAsync()
        {
            await _server.StopAsync();
            _server.Dispose();
        }

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
