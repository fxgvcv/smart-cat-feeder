using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using LocalEventGrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MQTTnet;
using MQTTnet.Protocol;

namespace LocalEventGrid.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class MqttBrokerCollection
{
    public const string Name = "mqtt-broker";
}

[Collection(MqttBrokerCollection.Name)]
public sealed class MqttBrokerServiceTests
{
    [Fact]
    public async Task Telemetry_publish_is_forwarded_as_cloud_event()
    {
        await using var harness = await BrokerHarness.StartAsync();
        const string payload = """{"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}""";

        var published = await harness.PublishAsync("feeder-01", "feeder/feeder-01/telemetry", payload);
        Assert.True(published.IsSuccess);

        var forwarded = await harness.Forwarder.WaitForAsync(1);
        Assert.Equal("feeder/feeder-01/telemetry", forwarded[0].PartitionKey);
        using var document = JsonDocument.Parse(forwarded[0].CloudEventJson);
        Assert.Equal("MQTT.EventPublished", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("local-event-grid", document.RootElement.GetProperty("source").GetString());
        Assert.Equal("feeder/feeder-01/telemetry", document.RootElement.GetProperty("subject").GetString());
        Assert.Equal(312.4m, document.RootElement.GetProperty("data").GetProperty("weight_g").GetDecimal());
    }

    [Fact]
    public async Task Status_and_tare_result_are_forwarded()
    {
        await using var harness = await BrokerHarness.StartAsync();

        Assert.True((await harness.PublishAsync("feeder-01", "feeder/feeder-01/status", """{"online":true}""")).IsSuccess);
        await harness.Forwarder.WaitForAsync(1);
        Assert.True((await harness.PublishAsync("feeder-01", "feeder/feeder-01/cmd/tare/result", """{"ok":true}""")).IsSuccess);

        var forwarded = await harness.Forwarder.WaitForAsync(2);
        Assert.Contains(forwarded, item => item.PartitionKey == "feeder/feeder-01/status");
        Assert.Contains(forwarded, item => item.PartitionKey == "feeder/feeder-01/cmd/tare/result");
    }

    [Fact]
    public async Task Publish_to_another_device_topic_is_not_forwarded()
    {
        await using var harness = await BrokerHarness.StartAsync();

        var result = await harness.PublishAsync("feeder-01", "feeder/feeder-02/telemetry", """{"ts":1}""");
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(MqttClientPublishReasonCode.NotAuthorized, result.ReasonCode);
        Assert.Empty(harness.Forwarder.Snapshot());
    }

    [Fact]
    public async Task Device_cannot_publish_cmd_tare()
    {
        // Behavior change: devices may publish only telemetry, status, and cmd/tare/result.
        await using var harness = await BrokerHarness.StartAsync();

        var result = await harness.PublishAsync("feeder-01", "feeder/feeder-01/cmd/tare", """{"request_id":"1"}""");
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(MqttClientPublishReasonCode.NotAuthorized, result.ReasonCode);
        Assert.Empty(harness.Forwarder.Snapshot());
    }

    [Fact]
    public async Task Commands_client_may_publish_cmd_tare_and_it_is_not_forwarded()
    {
        await using var harness = await BrokerHarness.StartAsync();

        Assert.True((await harness.PublishAsync("feeder-commands", "feeder/feeder-01/cmd/tare", """{"request_id":"1"}""")).IsSuccess);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Empty(harness.Forwarder.Snapshot());
    }

    [Fact]
    public async Task Empty_payload_is_forwarded()
    {
        await using var harness = await BrokerHarness.StartAsync();

        Assert.True((await harness.PublishAsync("feeder-01", "feeder/feeder-01/telemetry", payload: null)).IsSuccess);

        var forwarded = await harness.Forwarder.WaitForAsync(1);
        using var document = JsonDocument.Parse(forwarded[0].CloudEventJson);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("data_base64").GetString());
    }

    [Fact]
    public async Task Forwarder_failure_does_not_stop_the_broker()
    {
        await using var harness = await BrokerHarness.StartAsync(new RecordingForwarder { ThrowOnSend = true });

        await harness.PublishAsync("feeder-01", "feeder/feeder-01/telemetry", """{"ts":1}""");
        await Task.Delay(300, TestContext.Current.CancellationToken);

        var secondPublish = await Record.ExceptionAsync(() =>
            harness.PublishAsync("feeder-01", "feeder/feeder-01/status", """{"online":true}"""));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Null(secondPublish);
        Assert.Empty(harness.Forwarder.Snapshot());
    }

    [Fact]
    public async Task Last_will_status_is_forwarded()
    {
        await using var harness = await BrokerHarness.StartAsync();

        var factory = new MqttClientFactory();
        using var client = factory.CreateMqttClient();
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer("127.0.0.1", harness.Port)
            .WithClientId("feeder-01")
            .WithWillTopic("feeder/feeder-01/status")
            .WithWillPayload("""{"online":false}""")
            .Build();
        await client.ConnectAsync(options, TestContext.Current.CancellationToken);
        client.Dispose();

        var forwarded = await harness.Forwarder.WaitForAsync(1, TimeSpan.FromSeconds(8));
        Assert.Equal("feeder/feeder-01/status", forwarded[0].PartitionKey);
        using var document = JsonDocument.Parse(forwarded[0].CloudEventJson);
        Assert.False(document.RootElement.GetProperty("data").GetProperty("online").GetBoolean());
    }

    [Fact]
    public async Task Mqtt_port_configuration_key_is_honored()
    {
        await using var harness = await BrokerHarness.StartAsync(useMqttPortKey: true);
        Assert.True((await harness.PublishAsync("feeder-01", "feeder/feeder-01/status", """{"online":true}""")).IsSuccess);
        var forwarded = await harness.Forwarder.WaitForAsync(1);
        Assert.Equal("feeder/feeder-01/status", forwarded[0].PartitionKey);
    }

    [Fact]
    public void CopyPayload_handles_empty_and_non_empty_sequences()
    {
        Assert.Empty(MqttBrokerService.CopyPayload(System.Buffers.ReadOnlySequence<byte>.Empty));
        Assert.Equal("abc"u8.ToArray(), MqttBrokerService.CopyPayload(new System.Buffers.ReadOnlySequence<byte>("abc"u8.ToArray())));
    }

    private sealed class BrokerHarness : IAsyncDisposable
    {
        private readonly MqttBrokerService _service;
        private readonly CancellationTokenSource _cts = new();
        private IMqttClient? _publisher;
        private string? _publisherClientId;

        private BrokerHarness(MqttBrokerService service, RecordingForwarder forwarder, int port)
        {
            _service = service;
            Forwarder = forwarder;
            Port = port;
        }

        public RecordingForwarder Forwarder { get; }

        public int Port { get; }

        public static async Task<BrokerHarness> StartAsync(
            RecordingForwarder? forwarder = null,
            bool useMqttPortKey = false)
        {
            forwarder ??= new RecordingForwarder();
            var port = GetFreePort();
            var values = new Dictionary<string, string?>();
            if (useMqttPortKey)
            {
                values["Mqtt:Port"] = port.ToString();
            }
            else
            {
                values["MQTT_PORT"] = port.ToString();
            }

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            var service = new MqttBrokerService(
                forwarder,
                configuration,
                NullLogger<MqttBrokerService>.Instance,
                new TestLifetime());
            var harness = new BrokerHarness(service, forwarder, port);
            await service.StartAsync(harness._cts.Token);
            await harness.WaitUntilListeningAsync();
            return harness;
        }

        public async Task<MqttClientPublishResult> PublishAsync(string clientId, string topic, string? payload)
        {
            var client = await EnsurePublisherAsync(clientId);
            var builder = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce);
            if (payload is not null)
            {
                builder.WithPayload(payload);
            }

            return await client.PublishAsync(builder.Build(), TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await DisconnectPublisherAsync();
            await _cts.CancelAsync();
            await _service.StopAsync(CancellationToken.None);
            _service.Dispose();
            _cts.Dispose();
        }

        private async Task<IMqttClient> EnsurePublisherAsync(string clientId)
        {
            if (_publisher is { IsConnected: true } && _publisherClientId == clientId)
            {
                return _publisher;
            }

            await DisconnectPublisherAsync();
            var client = new MqttClientFactory().CreateMqttClient();
            var options = new MqttClientOptionsBuilder()
                .WithTcpServer("127.0.0.1", Port)
                .WithClientId(clientId)
                .Build();
            var connect = await client.ConnectAsync(options, TestContext.Current.CancellationToken);
            Assert.Equal(MqttClientConnectResultCode.Success, connect.ResultCode);
            _publisher = client;
            _publisherClientId = clientId;
            return client;
        }

        private async Task DisconnectPublisherAsync()
        {
            if (_publisher is null)
            {
                return;
            }

            if (_publisher.IsConnected)
            {
                await _publisher.DisconnectAsync(cancellationToken: TestContext.Current.CancellationToken);
            }

            _publisher.Dispose();
            _publisher = null;
            _publisherClientId = null;
        }

        private async Task WaitUntilListeningAsync()
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using var client = new TcpClient();
                    await client.ConnectAsync(IPAddress.Loopback, Port, TestContext.Current.CancellationToken);
                    return;
                }
                catch (SocketException)
                {
                    await Task.Delay(50, TestContext.Current.CancellationToken);
                }
            }

            throw new TimeoutException($"MQTT broker did not start on port {Port}.");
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

    private sealed class RecordingForwarder : IMqttEventForwarder
    {
        private readonly List<ForwardedEvent> _events = [];
        private readonly Lock _gate = new();

        public bool ThrowOnSend { get; init; }

        public Task SendAsync(string cloudEventJson, string partitionKey, CancellationToken cancellationToken)
        {
            if (ThrowOnSend)
            {
                throw new InvalidOperationException("forward failed");
            }

            lock (_gate)
            {
                _events.Add(new ForwardedEvent(cloudEventJson, partitionKey));
            }

            return Task.CompletedTask;
        }

        public IReadOnlyList<ForwardedEvent> Snapshot()
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }

        public async Task<IReadOnlyList<ForwardedEvent>> WaitForAsync(int count, TimeSpan? timeout = null)
        {
            var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
            while (DateTime.UtcNow < deadline)
            {
                var snapshot = Snapshot();
                if (snapshot.Count >= count)
                {
                    return snapshot;
                }

                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            throw new TimeoutException($"Expected {count} forwarded events, saw {Snapshot().Count}.");
        }
    }

    private sealed record ForwardedEvent(string CloudEventJson, string PartitionKey);

    private sealed class TestLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => CancellationToken.None;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication()
        {
        }
    }
}
