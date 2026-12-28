namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for one remote tare request.
/// </summary>
public sealed class TareRequestRow
{
    public required string RequestId { get; set; }

    public required string DeviceId { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public string? ErrorCode { get; set; }
}
