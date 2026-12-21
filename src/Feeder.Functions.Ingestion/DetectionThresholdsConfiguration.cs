using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Configuration;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Binds <see cref="DetectionThresholds"/> from the <c>Detection</c> configuration section
/// (e.g. <c>Detection__WindowSeconds</c>).
/// </summary>
public static class DetectionThresholdsConfiguration
{
    public static DetectionThresholds Bind(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(DetectionThresholdsBinding.SectionName);
        if (!section.Exists())
        {
            return new DetectionThresholds();
        }

        return section.Get<DetectionThresholds>() ?? new DetectionThresholds();
    }
}
