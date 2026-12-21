using Feeder.Application.Ingestion;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Outcome of <see cref="TelemetryEventMapper.Map"/>.
/// </summary>
public sealed record TelemetryMapResult(
    TelemetryMapOutcome Outcome,
    IncomingReading? Reading,
    string? Reason)
{
    public static TelemetryMapResult ForReading(IncomingReading reading) =>
        new(TelemetryMapOutcome.Reading, reading, Reason: null);

    public static TelemetryMapResult Skip(string reason) =>
        new(TelemetryMapOutcome.Skipped, Reading: null, reason);

    public static TelemetryMapResult Invalid(string reason) =>
        new(TelemetryMapOutcome.Invalid, Reading: null, reason);
}
