using Feeder.Domain.Services;

namespace Feeder.Application.Queries;

/// <summary>
/// Presence at query time plus the last status informative fields when known.
/// </summary>
public sealed record DevicePresenceResult(
    Presence Presence,
    PresenceReason? Reason,
    DateTimeOffset? LastSeenAt,
    bool? IsLastWill,
    string? Firmware,
    int? UptimeSeconds,
    int? Rssi,
    decimal? CalibrationFactor,
    DateTimeOffset? LastTareAt,
    bool? TimeSynced,
    DateTimeOffset? DeviceTimestamp);
