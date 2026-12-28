namespace Feeder.Application.Abstractions;

/// <summary>
/// Reads completed meals for one device.
/// </summary>
public interface IMealReadRepository
{
    /// <summary>
    /// Returns meals whose <see cref="StoredMeal.StartedAt"/> is in
    /// <c>[fromUtc, toUtc)</c>, ordered by <see cref="StoredMeal.StartedAt"/>.
    /// </summary>
    Task<IReadOnlyList<StoredMeal>> ListAsync(
        string deviceId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken);
}
