namespace Feeder.Application.Commands;

/// <summary>
/// Result of a remote tare attempt.
/// </summary>
public sealed record TareScaleResult(
    string DeviceId,
    string? RequestId,
    TareScaleOutcome Outcome,
    string? ErrorCode,
    double ElapsedSeconds,
    string? Reason);
