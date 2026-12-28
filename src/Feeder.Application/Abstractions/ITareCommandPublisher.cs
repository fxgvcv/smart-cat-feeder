namespace Feeder.Application.Abstractions;

/// <summary>
/// Publishes a tare command to a device. MQTT field names stay in Infrastructure.
/// </summary>
public interface ITareCommandPublisher
{
    Task PublishAsync(string deviceId, string requestId, CancellationToken cancellationToken);
}
