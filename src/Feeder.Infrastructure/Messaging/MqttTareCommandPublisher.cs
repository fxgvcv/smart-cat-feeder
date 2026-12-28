using System.Text;
using Feeder.Application.Abstractions;
using MQTTnet;
using MQTTnet.Protocol;

namespace Feeder.Infrastructure.Messaging;

/// <summary>
/// Publishes <c>cmd/tare</c> with MQTTnet. Client id is <c>feeder-commands</c>. QoS 1.
/// Payload field is contract <c>request_id</c>.
/// </summary>
public sealed class MqttTareCommandPublisher : ITareCommandPublisher, IAsyncDisposable
{
    private readonly MqttBrokerOptions _options;
    private readonly IMqttClient _client;
    private readonly bool _ownsClient;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public MqttTareCommandPublisher(MqttBrokerOptions options)
        : this(options, new MqttClientFactory().CreateMqttClient(), ownsClient: true)
    {
    }

    internal MqttTareCommandPublisher(MqttBrokerOptions options, IMqttClient client, bool ownsClient)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Host);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ClientId);

        _options = options;
        _client = client;
        _ownsClient = ownsClient;
    }

    /// <inheritdoc />
    public async Task PublishAsync(string deviceId, string requestId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);

            var payload = $$"""{"request_id":"{{requestId}}"}""";
            var message = new MqttApplicationMessageBuilder()
                .WithTopic($"feeder/{deviceId}/cmd/tare")
                .WithPayload(Encoding.UTF8.GetBytes(payload))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .WithRetainFlag(false)
                .Build();

            var result = await _client.PublishAsync(message, cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException(
                    $"MQTT publish of cmd/tare failed: {result.ReasonCode} {result.ReasonString}");
            }
        }
        finally
        {
            _gate.Release();
        }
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

        _gate.Dispose();
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_client.IsConnected)
        {
            return;
        }

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId(_options.ClientId)
            .WithCleanSession()
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(15));

        if (_options.UseTls)
        {
            builder.WithTlsOptions(tls => tls.UseTls());
        }

        var result = await _client.ConnectAsync(builder.Build(), cancellationToken).ConfigureAwait(false);
        if (result.ResultCode != MqttClientConnectResultCode.Success)
        {
            throw new InvalidOperationException(
                $"MQTT connect failed: {result.ResultCode} {result.ReasonString}");
        }
    }
}
