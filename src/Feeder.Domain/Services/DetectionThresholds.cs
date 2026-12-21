namespace Feeder.Domain.Services;

/// <summary>
/// Named thresholds for <see cref="MealDetector"/>.
/// Defaults match the v1 detection rules and the MQTT send threshold in the contract.
/// </summary>
public sealed record DetectionThresholds
{
    /// <summary>Minimum stable drop from the last baseline that opens a meal.</summary>
    public decimal MealMinDropGrams { get; init; } = 5m;

    /// <summary>Minimum stable increase above the baseline that is a refill.</summary>
    public decimal RefillMinIncreaseGrams { get; init; } = 5m;

    /// <summary>Seconds after the last drop before a matching stable reading can close a meal.</summary>
    public int MealEndStableSeconds { get; init; } = 60;

    /// <summary>
    /// Device send threshold from telemetry v1. A meal-end reading must differ from the
    /// current weight by less than this amount. Heartbeats repeat the current weight.
    /// </summary>
    public decimal DeviceMinChangeGrams { get; init; } = 3m;
}
