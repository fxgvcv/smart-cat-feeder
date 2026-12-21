using Feeder.Domain.Entities;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Stores telemetry readings that were accepted from a batch.
/// </summary>
public interface IReadingRepository
{
    /// <summary>
    /// Adds one reading. <paramref name="enqueuedAt"/> is when the message entered Event Hubs.
    /// Idempotent on (<see cref="WeightReading.DeviceId"/>, <see cref="WeightReading.Timestamp"/>):
    /// adding a reading that already exists is a no-op, not an error.
    /// Clock-suspect readings never advance <c>LastReadingAt</c>, so a redelivered batch
    /// stores them again; a non-idempotent insert would fail the transaction on every retry.
    /// </summary>
    void Add(WeightReading reading, DateTimeOffset enqueuedAt, bool isClockSuspect);
}
