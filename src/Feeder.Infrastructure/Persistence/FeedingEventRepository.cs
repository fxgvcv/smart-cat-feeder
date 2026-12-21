using Feeder.Application.Abstractions;
using Feeder.Domain.Events;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Maps meals and refills onto their persistence tables.
/// </summary>
public sealed class FeedingEventRepository : IFeedingEventRepository
{
    private readonly FeederDbContext _db;

    public FeedingEventRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public void Add(string deviceId, FeedingEvent feedingEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(feedingEvent);

        switch (feedingEvent)
        {
            case FeedingEvent.Meal meal:
                _db.Meals.Add(new MealRow
                {
                    DeviceId = deviceId,
                    StartedAt = meal.StartedAt,
                    EndedAt = meal.EndedAt,
                    ConsumedGrams = meal.ConsumedGrams
                });
                break;
            case FeedingEvent.Refill refill:
                _db.Refills.Add(new RefillRow
                {
                    DeviceId = deviceId,
                    At = refill.At,
                    AddedGrams = refill.AddedGrams
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(feedingEvent),
                    feedingEvent.GetType().Name,
                    "Unsupported feeding event type.");
        }
    }
}
