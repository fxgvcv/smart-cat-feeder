using Feeder.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Reads meals with EF Core. Uses the <c>(DeviceId, StartedAt)</c> index.
/// </summary>
public sealed class MealReadRepository : IMealReadRepository
{
    private readonly FeederDbContext _db;

    public MealReadRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredMeal>> ListAsync(
        string deviceId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var rows = await _db.Meals
            .AsNoTracking()
            .Where(row =>
                row.DeviceId == deviceId
                && row.StartedAt >= fromUtc
                && row.StartedAt < toUtc)
            .OrderBy(row => row.StartedAt)
            .Select(row => new StoredMeal(row.StartedAt, row.EndedAt, row.ConsumedGrams))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows;
    }
}
