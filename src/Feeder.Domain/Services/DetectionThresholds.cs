namespace Feeder.Domain.Services;

/// <summary>
/// Named thresholds for <see cref="MealDetector"/>.
/// Defaults match the v1 sliding-window detection rules.
/// </summary>
public sealed record DetectionThresholds
{
    /// <summary>Minimum drop below the highest stable weight in the window that opens a meal.</summary>
    public decimal MealMinDropGrams { get; init; } = 5m;

    /// <summary>Minimum increase above the lowest stable weight in the window that is a refill.</summary>
    public decimal RefillMinIncreaseGrams { get; init; } = 5m;

    /// <summary>Variations below this amount are treated as sensor noise.</summary>
    public decimal NoiseGrams { get; init; } = 3m;

    /// <summary>Sliding-window length, and the idle time after the last drop that closes a meal.</summary>
    public int WindowSeconds { get; init; } = 300;
}
