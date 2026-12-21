namespace Feeder.Domain.Entities;

/// <summary>
/// A telemetry weight reading from contract v1.
/// <see cref="Timestamp"/> is UTC, converted from the payload <c>ts</c> epoch milliseconds.
/// <see cref="WeightGrams"/> is grams after tare, one decimal place.
/// </summary>
public sealed record WeightReading(
    string DeviceId,
    DateTimeOffset Timestamp,
    decimal WeightGrams,
    bool IsStable,
    int Sequence);
