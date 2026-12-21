namespace Feeder.Application.Abstractions;

/// <summary>
/// Commits everything added for the current device in one transaction.
/// Concurrency tokens are an Infrastructure concern and are not modeled here.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
