namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for one stored telemetry reading.
/// </summary>
public sealed class ReadingRow
{
    public required string DeviceId { get; set; }

    public DateTimeOffset Timestamp { get; set; }

    public decimal WeightGrams { get; set; }

    public bool IsStable { get; set; }

    public int Sequence { get; set; }

    public DateTimeOffset EnqueuedAt { get; set; }

    public bool IsClockSuspect { get; set; }
}
