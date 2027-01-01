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
        // EnableRetryOnFailure rejects user-initiated transactions unless the
        // whole unit (existing-key lookup, SaveChanges, and commit) runs
        // inside the execution strategy.
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(
            async ct =>
            {
                await using var transaction = await _db.Database
                    .BeginTransactionAsync(ct)
                    .ConfigureAwait(false);

                await _readings.FlushPendingAsync(ct).ConfigureAwait(false);
                await _db.SaveChangesAsync(ct).ConfigureAwait(false);
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        _readings.ClearPending();
    }
}
