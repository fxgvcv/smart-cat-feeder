namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for one device's meal-detector snapshot.
/// </summary>
public sealed class DetectorStateRow
{
    public required string DeviceId { get; set; }

    public required string StateJson { get; set; }

    public DateTimeOffset? LastReadingAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
