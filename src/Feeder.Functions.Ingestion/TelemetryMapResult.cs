using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Outcome of <see cref="TelemetryEventMapper.Map"/>.
/// </summary>
public sealed record TelemetryMapResult(
    TelemetryMapOutcome Outcome,
    IncomingReading? Reading,
    DeviceStatus? Status,
    string? Reason,
    IncomingTareResult? TareResult = null)
{
    public static TelemetryMapResult ForReading(IncomingReading reading) =>
        new(TelemetryMapOutcome.Reading, reading, Status: null, Reason: null);

    public static TelemetryMapResult ForStatus(DeviceStatus status) =>
        new(TelemetryMapOutcome.Status, Reading: null, status, Reason: null);

    public static TelemetryMapResult ForTareResult(IncomingTareResult tareResult) =>
        new(TelemetryMapOutcome.TareResult, Reading: null, Status: null, Reason: null, tareResult);

    public static TelemetryMapResult Skip(string reason) =>
        new(TelemetryMapOutcome.Skipped, Reading: null, Status: null, reason);

    public static TelemetryMapResult Invalid(string reason) =>
        new(TelemetryMapOutcome.Invalid, Reading: null, Status: null, reason);
}
