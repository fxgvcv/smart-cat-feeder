using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Buffers readings and inserts only keys that are not already stored.
/// </summary>
public sealed class ReadingRepository : IReadingRepository
{
    private readonly FeederDbContext _db;
    private readonly List<PendingReading> _pending = [];

    public ReadingRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public void Add(WeightReading reading, DateTimeOffset enqueuedAt, bool isClockSuspect)
    {
        ArgumentNullException.ThrowIfNull(reading);
        _pending.Add(new PendingReading(reading, enqueuedAt, isClockSuspect));
    }

    /// <summary>
    /// Deduplicates the buffer, skips keys that already exist in the database or
    /// are already tracked from a previous execution-strategy attempt, and tracks
    /// the rest for insert. Must run inside the unit-of-work transaction.
    /// </summary>
    internal async Task FlushPendingAsync(CancellationToken cancellationToken)
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var unique = new List<PendingReading>(_pending.Count);
        var seen = new HashSet<(string DeviceId, DateTimeOffset Timestamp)>();
        foreach (var pending in _pending)
        {
            if (seen.Add((pending.Reading.DeviceId, pending.Reading.Timestamp)))
            {
                unique.Add(pending);
            }
        }

        foreach (var deviceGroup in unique.GroupBy(item => item.Reading.DeviceId, StringComparer.Ordinal))
        {
            var deviceId = deviceGroup.Key;
            var timestamps = deviceGroup.Select(item => item.Reading.Timestamp).ToList();
            var existing = await _db.Readings
                .Where(row => row.DeviceId == deviceId && timestamps.Contains(row.Timestamp))
                .Select(row => row.Timestamp)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var existingSet = existing.ToHashSet();
            var trackedSet = _db.Readings.Local
                .Where(row => row.DeviceId == deviceId)
                .Select(row => row.Timestamp)
                .ToHashSet();

            foreach (var pending in deviceGroup)
            {
                if (existingSet.Contains(pending.Reading.Timestamp)
                    || trackedSet.Contains(pending.Reading.Timestamp))
                {
                    continue;
                }

                _db.Readings.Add(new ReadingRow
                {
                    DeviceId = pending.Reading.DeviceId,
                    Timestamp = pending.Reading.Timestamp,
                    WeightGrams = pending.Reading.WeightGrams,
                    IsStable = pending.Reading.IsStable,
                    Sequence = pending.Reading.Sequence,
                    EnqueuedAt = pending.EnqueuedAt,
                    IsClockSuspect = pending.IsClockSuspect
                });
            }
        }
    }

    internal void ClearPending() => _pending.Clear();

    private readonly record struct PendingReading(
        WeightReading Reading,
        DateTimeOffset EnqueuedAt,
        bool IsClockSuspect);
}
