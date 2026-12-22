using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Logs a startup warning when Presence thresholds differ from Domain defaults.
/// </summary>
public sealed class PresenceThresholdsWarningService : IHostedService
{
    private readonly PresenceThresholds _thresholds;
    private readonly ILogger<PresenceThresholdsWarningService> _logger;

    public PresenceThresholdsWarningService(
        PresenceThresholds thresholds,
        ILogger<PresenceThresholdsWarningService> logger)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(logger);
        _thresholds = thresholds;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var warning = PresenceThresholdsBinding.NonDefaultWarning(_thresholds);
        if (warning is not null)
        {
            _logger.LogWarning("{Warning}", warning);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
