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
    private readonly bool _ownsClient;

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
        _options = BuildOptions(deviceId, host, port, _statusTopic);
    }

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
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_statusTopic)
            .WithPayload(payload.ToContractJson())
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .WithRetainFlag(true)
            .Build();
        return _client.PublishAsync(message, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(cancellationToken: CancellationToken.None).ConfigureAwait(false);
        }

        if (_ownsClient)
        {
            _client.Dispose();
        }
    }
}
