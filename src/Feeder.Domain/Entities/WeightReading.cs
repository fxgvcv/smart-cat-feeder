namespace Feeder.Domain.Entities;

/// <summary>
/// A telemetry weight reading from contract v1.
/// <see cref="Timestamp"/> is UTC, converted from the payload <c>ts</c> epoch milliseconds.
/// <see cref="WeightGrams"/> is grams after tare, one decimal place.
/// <see cref="LastTareAt"/> is optional telemetry <c>last_tare_ts</c>; <see langword="null"/> means the field was absent or 0 (never tared).
/// </summary>
public sealed record WeightReading(
    string DeviceId,
    DateTimeOffset Timestamp,
    decimal WeightGrams,
    bool IsStable,
    int Sequence,
    DateTimeOffset? LastTareAt = null);
