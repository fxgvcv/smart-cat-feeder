namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for one completed meal.
/// </summary>
public sealed class MealRow
{
    public long Id { get; set; }

    public required string DeviceId { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset EndedAt { get; set; }

    public decimal ConsumedGrams { get; set; }
}
