namespace Feeder.Domain.Entities;

/// <summary>
/// Last status message retained for a device.
/// <see cref="LastSeenAt"/> is the Event Hubs enqueue time of that message.
/// Informative contract fields are null for Last Will payloads.
/// </summary>
public sealed record DeviceStatus(
    string DeviceId,
    DateTimeOffset LastSeenAt,
    bool IsLastWill,
    string? Firmware,
    int? UptimeSeconds,
    int? Rssi,
    decimal? CalibrationFactor,
    DateTimeOffset? LastTareAt,
    bool? TimeSynced,
    DateTimeOffset? DeviceTimestamp);
