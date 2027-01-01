using Feeder.Domain.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Feeder.Infrastructure.Hosting;

/// <summary>
/// Warns at host start when Presence thresholds differ from Domain defaults.
/// </summary>
public sealed class PresenceThresholdsWarningService : IHostedService
{
    private readonly PresenceThresholds _thresholds;
    private readonly ILogger<PresenceThresholdsWarningService> _logger;
    private readonly string? _messagePrefix;
    private readonly bool _throwIfStopCancelled;

    public PresenceThresholdsWarningService(
        PresenceThresholds thresholds,
        ILogger<PresenceThresholdsWarningService> logger)
        : this(thresholds, logger, options: null)
    {
    }

    public PresenceThresholdsWarningService(
        PresenceThresholds thresholds,
        ILogger<PresenceThresholdsWarningService> logger,
        PresenceThresholdsWarningOptions? options)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(logger);
        _thresholds = thresholds;
        _logger = logger;
        _messagePrefix = options?.MessagePrefix;
        _throwIfStopCancelled = options?.ThrowIfStopCancelled ?? false;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(_thresholds);
        ArgumentNullException.ThrowIfNull(_logger);

        var warning = PresenceThresholdsBinding.NonDefaultWarning(_thresholds);
        if (warning is not null)
        {
            if (string.IsNullOrEmpty(_messagePrefix))
            {
                _logger.LogWarning("{Warning}", warning);
            }
            else
            {
                _logger.LogWarning("{Prefix}{Warning}", _messagePrefix, warning);
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_throwIfStopCancelled)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Task.CompletedTask;
    }
}
