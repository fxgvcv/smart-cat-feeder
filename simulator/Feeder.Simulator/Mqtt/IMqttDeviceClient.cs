using Feeder.Simulator.Device;

namespace Feeder.Simulator.Mqtt;

/// <summary>
/// Publishes telemetry and status exactly as the ESP32 would.
/// </summary>
public interface IMqttDeviceClient : IAsyncDisposable
{
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken cancellationToken = default);

    Task PublishTelemetryAsync(TelemetryPayload payload, CancellationToken cancellationToken = default);

    Task PublishStatusAsync(StatusPayload payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Closes the TCP session without sending MQTT DISCONNECT so the broker publishes Last Will.
    /// </summary>
    Task AbruptCloseAsync(CancellationToken cancellationToken = default);
}
