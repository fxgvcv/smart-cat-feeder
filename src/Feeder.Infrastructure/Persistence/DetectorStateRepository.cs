using Feeder.Application.Abstractions;
using Feeder.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Loads and stores detector snapshots. RowVersion stays on the tracked row.
/// </summary>
public sealed class DetectorStateRepository : IDetectorStateRepository
{
    private readonly FeederDbContext _db;

    public DetectorStateRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public async Task<DetectorState?> GetAsync(string deviceId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var row = await _db.DetectorStates
            .SingleOrDefaultAsync(state => state.DeviceId == deviceId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        return new DetectorState(DetectorSnapshotSerializer.Deserialize(row.StateJson), row.LastReadingAt);
    }

    /// <inheritdoc />
    public void Save(string deviceId, DetectorSnapshot snapshot, DateTimeOffset? lastReadingAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(snapshot);

        var json = DetectorSnapshotSerializer.Serialize(snapshot);
        var tracked = _db.DetectorStates.Local.FirstOrDefault(state => state.DeviceId == deviceId);
        if (tracked is null)
        {
            _db.DetectorStates.Add(new DetectorStateRow
            {
                DeviceId = deviceId,
                StateJson = json,
                LastReadingAt = lastReadingAt
            });
            return;
        }

        tracked.StateJson = json;
        tracked.LastReadingAt = lastReadingAt;
    }
}
