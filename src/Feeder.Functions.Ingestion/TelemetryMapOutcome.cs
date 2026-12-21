namespace Feeder.Functions.Ingestion;

/// <summary>
/// Result of mapping one Event Hubs CloudEvent.
/// </summary>
public enum TelemetryMapOutcome
{
    /// <summary>Subject and payload produced a valid telemetry reading.</summary>
    Reading,

    /// <summary>Recognized non-telemetry subject (status, tare result, or anything else).</summary>
    Skipped,

    /// <summary>CloudEvent or telemetry payload failed validation.</summary>
    Invalid
}
