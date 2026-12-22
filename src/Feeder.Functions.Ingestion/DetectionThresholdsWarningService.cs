using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Logs a startup warning when Detection thresholds differ from Domain defaults.
/// </summary>
public sealed class DetectionThresholdsWarningService : IHostedService
{
    private readonly DetectionThresholds _thresholds;
    private readonly ILogger<DetectionThresholdsWarningService> _logger;

    public DetectionThresholdsWarningService(
        DetectionThresholds thresholds,
        ILogger<DetectionThresholdsWarningService> logger)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(logger);
        _thresholds = thresholds;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var warning = DetectionThresholdsBinding.NonDefaultWarning(_thresholds);
        if (warning is not null)
        {
            _logger.LogWarning("{Warning}", warning);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
