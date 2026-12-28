using System.Collections.Concurrent;
using System.Text;
using Feeder.Simulator.Device;
using MQTTnet;
using MQTTnet.Protocol;

namespace Feeder.Simulator.Mqtt;

/// <summary>
/// MQTTnet client: client id = device id, Last Will retained on status, QoS 0 publishes.
/// </summary>
public sealed class MqttDeviceClient : IMqttDeviceClient
{
    private readonly IMqttClient _client;
    private readonly MqttClientOptions _options;
    private readonly string _telemetryTopic;
    private readonly string _statusTopic;
    private readonly string _tareCommandTopic;
    private readonly string _tareResultTopic;
    private readonly ConcurrentQueue<string> _tareCommands = new();
    private readonly bool _ownsClient;
    private bool _abruptlyClosed;
    private bool _tareHandlerAttached;

    public MqttDeviceClient(string deviceId, string host, int port)
        : this(new MqttClientFactory().CreateMqttClient(), deviceId, host, port, ownsClient: true)
    {
    }

    internal MqttDeviceClient(IMqttClient client, string deviceId, string host, int port, bool ownsClient)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        _client = client;
        _ownsClient = ownsClient;
        _telemetryTopic = $"feeder/{deviceId}/telemetry";
        _statusTopic = $"feeder/{deviceId}/status";
        _tareCommandTopic = $"feeder/{deviceId}/cmd/tare";
        _tareResultTopic = $"feeder/{deviceId}/cmd/tare/result";
        _options = BuildOptions(deviceId, host, port, _statusTopic);
    }

    public bool IsConnected => !_abruptlyClosed && _client.IsConnected;

    public static MqttClientOptions BuildOptions(string deviceId, string host, int port, string? statusTopic = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        statusTopic ??= $"feeder/{deviceId}/status";

        return new MqttClientOptionsBuilder()
            .WithTcpServer(host, port)
            .WithClientId(deviceId)
            .WithCleanSession()
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(15))
            .WithWillTopic(statusTopic)
            .WithWillPayload(Encoding.UTF8.GetBytes(StatusPayload.LastWill.ToContractJson()))
            .WithWillQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .WithWillRetain(true)
            .Build();
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_abruptlyClosed, this);

        if (_client.IsConnected)
        {
            return;
        }

        var result = await _client.ConnectAsync(_options, cancellationToken).ConfigureAwait(false);
        if (result.ResultCode != MqttClientConnectResultCode.Success)
        {
            throw new InvalidOperationException($"MQTT connect failed: {result.ResultCode} {result.ReasonString}");
        }
    }

    public Task PublishTelemetryAsync(TelemetryPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ObjectDisposedException.ThrowIf(_abruptlyClosed, this);
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_telemetryTopic)
            .WithPayload(payload.ToContractJson())
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .WithRetainFlag(false)
            .Build();
        return _client.PublishAsync(message, cancellationToken);
    }

    public Task PublishStatusAsync(StatusPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ObjectDisposedException.ThrowIf(_abruptlyClosed, this);
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_statusTopic)
            .WithPayload(payload.ToContractJson())
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .WithRetainFlag(true)
            .Build();
        return _client.PublishAsync(message, cancellationToken);
    }

    public async Task SubscribeToTareCommandsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_abruptlyClosed, this);
        if (!_tareHandlerAttached)
        {
            _client.ApplicationMessageReceivedAsync += OnMessageAsync;
            _tareHandlerAttached = true;
        }

        var subscribe = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(_tareCommandTopic, MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();
        var result = await _client.SubscribeAsync(subscribe, cancellationToken).ConfigureAwait(false);
        foreach (var item in result.Items)
        {
            if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
            {
                throw new InvalidOperationException($"MQTT subscribe to {_tareCommandTopic} failed: {item.ResultCode}.");
            }
        }
    }

    public bool TryDequeueTareCommand(out string payloadJson) =>
        _tareCommands.TryDequeue(out payloadJson!);

    public Task PublishTareResultAsync(
        string requestId,
        bool ok,
        long tsMs,
        string? error,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        ObjectDisposedException.ThrowIf(_abruptlyClosed, this);

        var okText = ok ? "true" : "false";
        var payload = ok
            ? $$"""{"request_id":"{{requestId}}","ok":{{okText}},"ts":{{tsMs}}}"""
            : $$"""{"request_id":"{{requestId}}","ok":{{okText}},"ts":{{tsMs}},"error":"{{error}}"}""";

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_tareResultTopic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .WithRetainFlag(false)
            .Build();
        return _client.PublishAsync(message, cancellationToken);
    }

    public Task AbruptCloseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_abruptlyClosed)
        {
            return Task.CompletedTask;
        }

        _abruptlyClosed = true;
        // Dispose without DisconnectAsync so the broker publishes Last Will.
        _client.Dispose();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_abruptlyClosed)
        {
            return;
        }

        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(cancellationToken: CancellationToken.None).ConfigureAwait(false);
        }

        if (_ownsClient)
        {
            _client.Dispose();
        }
    }

    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        if (!string.Equals(args.ApplicationMessage.Topic, _tareCommandTopic, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var payloadJson = args.ApplicationMessage.ConvertPayloadToString() ?? string.Empty;
        _tareCommands.Enqueue(payloadJson);
        return Task.CompletedTask;
    }
}
