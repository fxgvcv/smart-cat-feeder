namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Persistence model for one detected refill.
/// </summary>
public sealed class RefillRow
{
    public long Id { get; set; }

    public required string DeviceId { get; set; }

    public DateTimeOffset At { get; set; }

    public decimal AddedGrams { get; set; }
}
