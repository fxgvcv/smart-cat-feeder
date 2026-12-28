namespace Feeder.Application.Abstractions;

/// <summary>
/// One completed meal as stored for a device.
/// </summary>
public sealed record StoredMeal(
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    decimal ConsumedGrams);
