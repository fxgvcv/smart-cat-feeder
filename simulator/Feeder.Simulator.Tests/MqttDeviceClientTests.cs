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

    [Fact]
    public async Task Subscribe_queues_tare_commands_and_publishes_results()
    {
        await using var broker = await TestBroker.StartAsync();
        await using var device = new MqttDeviceClient("feeder-01", "127.0.0.1", broker.Port);
        await device.ConnectAsync(TestContext.Current.CancellationToken);
        await device.SubscribeToTareCommandsAsync(TestContext.Current.CancellationToken);
        await device.SubscribeToTareCommandsAsync(TestContext.Current.CancellationToken);

        await PublishAsync(
            broker.Port,
            "feeder/feeder-01/status",
            """{"online":true}""",
            TestContext.Current.CancellationToken);
        await PublishAsync(
            broker.Port,
            "feeder/feeder-01/cmd/tare",
            """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""",
            TestContext.Current.CancellationToken);

        var payload = await WaitForTareCommandAsync(device);
        Assert.Contains("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", payload, StringComparison.Ordinal);
        Assert.False(device.TryDequeueTareCommand(out _));

        await device.PublishTareResultAsync(
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            ok: true,
            tsMs: 1_765_890_000_000,
            error: null,
            TestContext.Current.CancellationToken);
        await device.PublishTareResultAsync(
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            ok: false,
            tsMs: 1_765_890_000_001,
            error: "HX711_NOT_READY",
            TestContext.Current.CancellationToken);

        var messages = await broker.WaitForAsync(4);
        Assert.Contains(
            messages,
            item => item.Topic == "feeder/feeder-01/cmd/tare/result"
                && item.Payload.Contains("\"ok\":true", StringComparison.Ordinal)
                && !item.Retain);
        Assert.Contains(
            messages,
            item => item.Topic == "feeder/feeder-01/cmd/tare/result"
                && item.Payload.Contains("HX711_NOT_READY", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Subscribe_throws_when_the_broker_denies_the_topic()
    {
        var client = Substitute.For<IMqttClient>();
        var topic = new MQTTnet.Packets.MqttTopicFilter { Topic = "feeder/feeder-01/cmd/tare" };
        var denied = new MqttClientSubscribeResult(
            1,
            [new MqttClientSubscribeResultItem(topic, MqttClientSubscribeResultCode.NotAuthorized)],
            reasonString: "denied",
            userProperties: []);
        client.SubscribeAsync(Arg.Any<MqttClientSubscribeOptions>(), Arg.Any<CancellationToken>())
            .Returns(denied);
        await using var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => device.SubscribeToTareCommandsAsync(TestContext.Current.CancellationToken));
        Assert.Contains("MQTT subscribe", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Incoming_non_tare_topic_is_ignored_and_abrupt_close_blocks_tare_publish()
    {
        var client = Substitute.For<IMqttClient>();
        Func<MqttApplicationMessageReceivedEventArgs, Task>? handler = null;
        client.ApplicationMessageReceivedAsync += Arg.Do<Func<MqttApplicationMessageReceivedEventArgs, Task>>(
            added => handler += added);
        client.SubscribeAsync(Arg.Any<MqttClientSubscribeOptions>(), Arg.Any<CancellationToken>())
            .Returns(
                new MqttClientSubscribeResult(
                    1,
                    [
                        new MqttClientSubscribeResultItem(
                            new MQTTnet.Packets.MqttTopicFilter { Topic = "feeder/feeder-01/cmd/tare" },
                            MqttClientSubscribeResultCode.GrantedQoS1)
                    ],
                    reasonString: null,
                    userProperties: []));
        var device = new MqttDeviceClient(client, "feeder-01", "127.0.0.1", 1883, ownsClient: false);

        await device.SubscribeToTareCommandsAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(handler);

        var other = new MqttApplicationMessageBuilder()
            .WithTopic("feeder/feeder-01/telemetry")
            .WithPayload("{}")
            .Build();
        await handler!(
            new MqttApplicationMessageReceivedEventArgs(
                "feeder-01",
                other,
                new MQTTnet.Packets.MqttPublishPacket(),
                (_, _) => Task.CompletedTask));
        Assert.False(device.TryDequeueTareCommand(out _));

        var command = new MqttApplicationMessageBuilder()
            .WithTopic("feeder/feeder-01/cmd/tare")
            .WithPayload("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""")
            .Build();
        await handler(
            new MqttApplicationMessageReceivedEventArgs(
                "feeder-01",
                command,
                new MQTTnet.Packets.MqttPublishPacket(),
                (_, _) => Task.CompletedTask));
        Assert.True(device.TryDequeueTareCommand(out var queued));
        Assert.Contains("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", queued, StringComparison.Ordinal);

        await device.AbruptCloseAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => device.SubscribeToTareCommandsAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => device.PublishTareResultAsync(
                "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
                ok: true,
                tsMs: 1,
                error: null,
                TestContext.Current.CancellationToken));
        await device.DisposeAsync();
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task PublishAsync(
        int port,
        string topic,
        string payload,
        CancellationToken cancellationToken)
    {
        var factory = new MqttClientFactory();
        using var publisher = factory.CreateMqttClient();
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer("127.0.0.1", port)
            .WithClientId($"publisher-{Guid.NewGuid():N}")
            .Build();
        await publisher.ConnectAsync(options, cancellationToken);
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .Build();
        await publisher.PublishAsync(message, cancellationToken);
        await publisher.DisconnectAsync(cancellationToken: cancellationToken);
    }

    private static async Task<string> WaitForTareCommandAsync(MqttDeviceClient device)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        while (!cts.IsCancellationRequested)
        {
            if (device.TryDequeueTareCommand(out var payload))
            {
                return payload;
            }

            await Task.Delay(25, cts.Token);
        }

        throw new TimeoutException("Timed out waiting for a tare command.");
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
