using Feeder.Domain.Entities;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Stores telemetry readings that were accepted from a batch.
/// </summary>
public interface IReadingRepository
{
    /// <summary>
    /// Adds one reading. <paramref name="enqueuedAt"/> is when the message entered Event Hubs.
    /// </summary>
    void Add(WeightReading reading, DateTimeOffset enqueuedAt, bool isClockSuspect);
}
