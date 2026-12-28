using System.Net;
using System.Net.Sockets;
using System.Text;
using Feeder.Infrastructure.Messaging;
using MQTTnet;
using MQTTnet.Server;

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
