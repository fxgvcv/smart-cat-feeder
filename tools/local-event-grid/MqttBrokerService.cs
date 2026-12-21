using System.Buffers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet.Protocol;
using MQTTnet.Server;

namespace LocalEventGrid;

/// <summary>
/// Hosted MQTTnet broker: topic-space checks, CloudEvent envelopes, Event Hubs forward.
/// </summary>
internal sealed class MqttBrokerService : BackgroundService
{
    private readonly IMqttEventForwarder _forwarder;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MqttBrokerService> _logger;
    private readonly IHostApplicationLifetime _lifetime;

    public MqttBrokerService(
        IMqttEventForwarder forwarder,
        IConfiguration configuration,
        ILogger<MqttBrokerService> logger,
        IHostApplicationLifetime lifetime)
    {
        _forwarder = forwarder;
        _configuration = configuration;
        _logger = logger;
        _lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var port = 1883;
        var portText = _configuration["MQTT_PORT"] ?? _configuration["Mqtt:Port"];
        if (!string.IsNullOrWhiteSpace(portText) && int.TryParse(portText, out var parsedPort))
        {
            port = parsedPort;
        }

        var options = new MqttServerOptionsBuilder()
            .WithDefaultEndpoint()
            .WithDefaultEndpointPort(port)
            .Build();

        var mqttServer = new MqttServerFactory().CreateMqttServer(options);
        mqttServer.InterceptingPublishAsync += args => OnPublishAsync(args, stoppingToken);

        await mqttServer.StartAsync().ConfigureAwait(false);
        _logger.LogInformation("Local Event Grid MQTT broker listening on port {Port} without TLS or authentication.", port);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is shutting down.
        }
        finally
        {
            await mqttServer.StopAsync().ConfigureAwait(false);
            mqttServer.Dispose();
            _lifetime.StopApplication();
        }
    }

    private async Task OnPublishAsync(InterceptingPublishEventArgs args, CancellationToken stoppingToken)
    {
        var topic = args.ApplicationMessage.Topic;
        if (!TopicSpace.TryAuthorizePublish(args.ClientId, topic, out var reason))
        {
            _logger.LogWarning("Rejected MQTT publish: {Reason}", reason);
            args.ProcessPublish = false;
            args.Response.ReasonCode = MqttPubAckReasonCode.NotAuthorized;
            return;
        }

        if (!MqttRouteFilter.ShouldForward(topic))
        {
            return;
        }

        var payload = CopyPayload(args.ApplicationMessage.Payload);
        var envelope = CloudEventEnvelope.Create(topic, payload, DateTimeOffset.UtcNow, Guid.NewGuid());

        try
        {
            await _forwarder.SendAsync(envelope, topic, stoppingToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to forward MQTT topic {Topic} to Event Hubs.", topic);
        }
    }

    internal static byte[] CopyPayload(ReadOnlySequence<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return [];
        }

        return payload.ToArray();
    }
}
