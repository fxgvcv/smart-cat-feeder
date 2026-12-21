using Feeder.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Commits buffered readings and tracked meals, refills, and detector state together.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly FeederDbContext _db;
    private readonly ReadingRepository _readings;

    public UnitOfWork(FeederDbContext db, ReadingRepository readings)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(readings);
        _db = db;
        _readings = readings;
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        await _readings.FlushPendingAsync(cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        _readings.ClearPending();
    }
}
