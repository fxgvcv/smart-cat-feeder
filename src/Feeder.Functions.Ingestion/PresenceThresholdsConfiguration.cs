using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Configuration;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Binds <see cref="PresenceThresholds"/> from the <c>Presence</c> configuration section
/// (e.g. <c>Presence__OfflineAfterSeconds</c>).
/// </summary>
public static class PresenceThresholdsConfiguration
{
    public static PresenceThresholds Bind(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(PresenceThresholdsBinding.SectionName);
        if (!section.Exists())
        {
            return new PresenceThresholds();
        }

        return section.Get<PresenceThresholds>() ?? new PresenceThresholds();
    }
}
