using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using MQTTnet;
using MQTTnet.Server;
using NSubstitute;

namespace Feeder.Simulator.Tests;

public sealed class MqttDeviceClientTests
{
    [Fact]
    public async Task Connect_publish_and_dispose_round_trip_against_a_local_broker()
    {
        await using var broker = await TestBroker.StartAsync();
        await using var device = new MqttDeviceClient("feeder-01", "127.0.0.1", broker.Port);

        await device.ConnectAsync(TestContext.Current.CancellationToken);
        await device.PublishStatusAsync(
            StatusPayload.OnlineStatus(1_765_890_000_000, uptimeSeconds: 1),
            TestContext.Current.CancellationToken);
        await device.PublishTelemetryAsync(
            new TelemetryPayload(1_765_890_000_000, 312.4m, true, 0),
            TestContext.Current.CancellationToken);

        var messages = await broker.WaitForAsync(2);
        Assert.Contains(messages, item => item.Topic == "feeder/feeder-01/status" && item.Retain);
        Assert.Contains(
            messages,
            item => item.Topic == "feeder/feeder-01/telemetry"
                && item.Payload.Contains("312.4", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Connect_is_a_no_op_when_already_connected()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(true);
        await using var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: false);

        await device.ConnectAsync(TestContext.Current.CancellationToken);

        await client.DidNotReceive().ConnectAsync(Arg.Any<MqttClientOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Connect_throws_when_the_broker_is_unreachable()
    {
        var port = GetFreePort();
        await using var device = new MqttDeviceClient("feeder-01", "127.0.0.1", port);

        await Assert.ThrowsAnyAsync<Exception>(
            () => device.ConnectAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Dispose_disconnects_when_connected_and_disposes_owned_client()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(true);
        var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: true);

        await device.DisposeAsync();

        await client.Received().DisconnectAsync(
            Arg.Any<MqttClientDisconnectOptions>(),
            Arg.Any<CancellationToken>());
        client.Received(1).Dispose();
    }

    [Fact]
    public async Task Abrupt_close_disposes_without_disconnect()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(true);
        var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: true);

        await device.AbruptCloseAsync(TestContext.Current.CancellationToken);

        await client.DidNotReceive().DisconnectAsync(
            Arg.Any<MqttClientDisconnectOptions>(),
            Arg.Any<CancellationToken>());
        client.Received(1).Dispose();
        Assert.False(device.IsConnected);

        await device.DisposeAsync();
        await client.DidNotReceive().DisconnectAsync(
            Arg.Any<MqttClientDisconnectOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dispose_skips_dispose_when_client_is_not_owned()
    {
        var client = Substitute.For<IMqttClient>();
        client.IsConnected.Returns(false);
        var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: false);

        await device.DisposeAsync();

        client.DidNotReceive().Dispose();
    }

    [Fact]
    public void Public_constructor_accepts_device_host_and_port()
    {
        var device = new MqttDeviceClient("feeder-02", "127.0.0.1", 1883);
        Assert.NotNull(device);
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private sealed class TestBroker : IAsyncDisposable
    {
        private readonly MqttServer _server;
        private readonly List<(string Topic, string Payload, bool Retain)> _messages = [];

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
                var sequence = args.ApplicationMessage.Payload;
                var bytes = sequence.IsEmpty ? [] : sequence.ToArray();
                var payload = Encoding.UTF8.GetString(bytes);
                lock (broker._messages)
                {
                    broker._messages.Add((
                        args.ApplicationMessage.Topic,
                        payload,
                        args.ApplicationMessage.Retain));
                }

                return Task.CompletedTask;
            };
            await server.StartAsync();
            return broker;
        }

        public async Task<IReadOnlyList<(string Topic, string Payload, bool Retain)>> WaitForAsync(int count)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            while (!cts.IsCancellationRequested)
            {
                lock (_messages)
                {
                    if (_messages.Count >= count)
                    {
                        return _messages.ToList();
                    }
                }

                await Task.Delay(25, cts.Token);
            }

            lock (_messages)
            {
                Assert.Fail($"Expected {count} MQTT messages, saw {_messages.Count}.");
                return _messages;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _server.StopAsync();
            _server.Dispose();
        }
    }
}
