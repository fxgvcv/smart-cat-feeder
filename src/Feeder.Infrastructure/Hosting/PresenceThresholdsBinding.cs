using Feeder.Domain.Services;

namespace Feeder.Infrastructure.Hosting;

/// <summary>
/// Helpers for binding and validating <see cref="PresenceThresholds"/> from configuration.
/// </summary>
public static class PresenceThresholdsBinding
{
    public const string SectionName = "Presence";

    public static readonly PresenceThresholds Defaults = new();

    public static bool IsDefault(PresenceThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        return thresholds == Defaults;
    }

    /// <summary>
    /// Warning when thresholds differ from Domain defaults.
    /// Returns null when defaults are in use.
    /// </summary>
    public static string? NonDefaultWarning(PresenceThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        if (IsDefault(thresholds))
        {
            return null;
        }

        return
            $"Presence thresholds are non-default " +
            $"(OfflineAfterSeconds={thresholds.OfflineAfterSeconds}). " +
            "Default is OfflineAfterSeconds=600.";
    }
}
