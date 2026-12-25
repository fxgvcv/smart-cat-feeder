using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Feeder.Mcp;

/// <summary>
/// Warns at MCP host start when Presence thresholds differ from Domain defaults.
/// </summary>
public sealed class PresenceThresholdsWarningService(
    PresenceThresholds thresholds,
    ILogger<PresenceThresholdsWarningService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(logger);

        var warning = PresenceThresholdsBinding.NonDefaultWarning(thresholds);
        if (warning is not null)
        {
            logger.LogWarning("MCP Presence thresholds: {Warning}", warning);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
