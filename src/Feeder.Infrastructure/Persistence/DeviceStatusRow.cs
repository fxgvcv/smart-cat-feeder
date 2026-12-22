namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for the last status message of one device.
/// </summary>
public sealed class DeviceStatusRow
{
    public required string DeviceId { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public bool IsLastWill { get; set; }

    public string? Firmware { get; set; }

    public int? UptimeSeconds { get; set; }

    public int? Rssi { get; set; }

    public decimal? CalibrationFactor { get; set; }

    public DateTimeOffset? LastTareAt { get; set; }

    public bool? TimeSynced { get; set; }

    public DateTimeOffset? DeviceTimestamp { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
