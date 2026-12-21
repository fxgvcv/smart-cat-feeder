namespace Feeder.Application.Ingestion;

/// <summary>
/// Clock-skew settings for <see cref="ProcessTelemetryBatch"/>.
/// </summary>
public sealed record ProcessTelemetryBatchOptions
{
    /// <summary>
    /// Readings whose timestamp is more than this many seconds away from
    /// <see cref="IncomingReading.EnqueuedAt"/> are clock-suspect.
    /// </summary>
    public int ClockSkewToleranceSeconds { get; init; } = 60;
}
