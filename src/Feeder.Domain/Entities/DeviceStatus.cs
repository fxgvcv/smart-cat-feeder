namespace Feeder.Domain.Entities;

/// <summary>
/// Last status message retained for a device.
/// <see cref="LastSeenAt"/> is the Event Hubs enqueue time of that message.
/// Incoming Last Will payloads carry null informative fields. After a stored status exists,
/// Application keeps those fields and sets <see cref="IsLastWill"/>.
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
