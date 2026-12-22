using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Loads and stores device status rows. "Only if newer" stays in Application.
/// </summary>
public sealed class DeviceStatusRepository : IDeviceStatusRepository
{
    private readonly FeederDbContext _db;

    public DeviceStatusRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public async Task<DeviceStatus?> GetAsync(string deviceId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var row = await _db.DeviceStatuses
            .SingleOrDefaultAsync(status => status.DeviceId == deviceId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        return ToDomain(row);
    }

    /// <inheritdoc />
    public void Upsert(DeviceStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentException.ThrowIfNullOrWhiteSpace(status.DeviceId);

        var tracked = _db.DeviceStatuses.Local.FirstOrDefault(row => row.DeviceId == status.DeviceId);
        if (tracked is null)
        {
            _db.DeviceStatuses.Add(ToRow(status));
            return;
        }

        Apply(tracked, status);
    }

    private static DeviceStatus ToDomain(DeviceStatusRow row) =>
        new(
            row.DeviceId,
            row.LastSeenAt,
            row.IsLastWill,
            row.Firmware,
            row.UptimeSeconds,
            row.Rssi,
            row.CalibrationFactor,
            row.LastTareAt,
            row.TimeSynced,
            row.DeviceTimestamp);

    private static DeviceStatusRow ToRow(DeviceStatus status) =>
        new()
        {
            DeviceId = status.DeviceId,
            LastSeenAt = status.LastSeenAt,
            IsLastWill = status.IsLastWill,
            Firmware = status.Firmware,
            UptimeSeconds = status.UptimeSeconds,
            Rssi = status.Rssi,
            CalibrationFactor = status.CalibrationFactor,
            LastTareAt = status.LastTareAt,
            TimeSynced = status.TimeSynced,
            DeviceTimestamp = status.DeviceTimestamp
        };

    private static void Apply(DeviceStatusRow row, DeviceStatus status)
    {
        row.LastSeenAt = status.LastSeenAt;
        row.IsLastWill = status.IsLastWill;
        row.Firmware = status.Firmware;
        row.UptimeSeconds = status.UptimeSeconds;
        row.Rssi = status.Rssi;
        row.CalibrationFactor = status.CalibrationFactor;
        row.LastTareAt = status.LastTareAt;
        row.TimeSynced = status.TimeSynced;
        row.DeviceTimestamp = status.DeviceTimestamp;
    }
}
