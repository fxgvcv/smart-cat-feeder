namespace Feeder.Functions.Ingestion;

/// <summary>
/// Result of mapping one Event Hubs CloudEvent.
/// </summary>
public enum TelemetryMapOutcome
{
    /// <summary>Subject and payload produced a valid telemetry reading.</summary>
    Reading,

    /// <summary>Subject and payload produced a valid device status (including Last Will).</summary>
    Status,

    /// <summary>Subject and payload produced a valid tare result.</summary>
    TareResult,

    /// <summary>Recognized non-ingestion subject.</summary>
    Skipped,

    /// <summary>CloudEvent or payload failed validation.</summary>
    Invalid
}
