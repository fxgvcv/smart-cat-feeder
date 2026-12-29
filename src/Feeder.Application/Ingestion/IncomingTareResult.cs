namespace Feeder.Application.Ingestion;

/// <summary>
/// One mapped <c>cmd/tare/result</c> payload.
/// </summary>
public sealed record IncomingTareResult(
    string DeviceId,
    string RequestId,
    bool Ok,
    DateTimeOffset Timestamp,
    string? Error);
