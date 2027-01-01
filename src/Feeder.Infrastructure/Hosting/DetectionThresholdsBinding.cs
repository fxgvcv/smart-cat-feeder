using Feeder.Domain.Services;

namespace Feeder.Infrastructure.Hosting;

/// <summary>
/// Helpers for binding and validating <see cref="DetectionThresholds"/> from configuration.
/// Clock-skew tolerance (<see cref="Feeder.Application.Ingestion.ProcessTelemetryBatchOptions.ClockSkewToleranceSeconds"/>)
/// is never scaled with demo speed.
/// </summary>
public static class DetectionThresholdsBinding
{
    public const string SectionName = "Detection";

    public static readonly DetectionThresholds Defaults = new();

    public static bool IsDefault(DetectionThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        return thresholds == Defaults;
    }

    /// <summary>
    /// Warning when thresholds differ from Domain defaults (e.g. accelerated local demos).
    /// Returns null when defaults are in use.
    /// </summary>
    public static string? NonDefaultWarning(DetectionThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        if (IsDefault(thresholds))
        {
            return null;
        }

        return
            $"Detection thresholds are non-default " +
            $"(WindowSeconds={thresholds.WindowSeconds}, " +
            $"MealMinDropGrams={thresholds.MealMinDropGrams}, " +
            $"RefillMinIncreaseGrams={thresholds.RefillMinIncreaseGrams}, " +
            $"NoiseGrams={thresholds.NoiseGrams}). " +
            "Defaults are WindowSeconds=300. Clock-skew tolerance (60 s) is not scaled.";
    }
}
