namespace Feeder.Domain.Services;

/// <summary>
/// One stable sample kept in the detector window.
/// </summary>
public sealed record DetectorWindowSample(DateTimeOffset Timestamp, decimal WeightGrams);

/// <summary>
/// Immutable copy of everything <see cref="MealDetector"/> needs to resume.
/// </summary>
public sealed record DetectorSnapshot(
    IReadOnlyList<DetectorWindowSample> Window,
    bool MealOpen,
    DateTimeOffset MealStartedAt,
    decimal MealStartGrams,
    decimal MealLowestGrams,
    DateTimeOffset LastDropAt,
    DateTimeOffset? LastProcessedAt,
    DateTimeOffset? LastTareAt = null);
