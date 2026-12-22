namespace Feeder.Domain.Services;

/// <summary>
/// Named thresholds for <see cref="DevicePresence"/>.
/// Defaults match the v1 offline rule (two missed 5-minute heartbeats).
/// </summary>
public sealed record PresenceThresholds
{
    /// <summary>
    /// Seconds without a newer status after which a device is Offline (Silent).
    /// </summary>
    public int OfflineAfterSeconds { get; init; } = 600;
}
