namespace Feeder.Domain.Events;

/// <summary>
/// A completed meal or a refill detected from stable weight readings.
/// </summary>
public abstract record FeedingEvent
{
    private FeedingEvent()
    {
    }

    /// <summary>
    /// A meal that started on a stable drop and later closed.
    /// </summary>
    public sealed record Meal(
        DateTimeOffset StartedAt,
        DateTimeOffset EndedAt,
        decimal ConsumedGrams) : FeedingEvent;

    /// <summary>
    /// A stable increase of at least the refill threshold above the baseline.
    /// </summary>
    public sealed record Refill(
        DateTimeOffset At,
        decimal AddedGrams) : FeedingEvent;
}
