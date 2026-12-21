using Feeder.Domain.Services;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Loads and stores <see cref="MealDetector"/> state per device.
/// </summary>
public interface IDetectorStateRepository
{
    /// <summary>
    /// Returns stored state, or <see langword="null"/> when the device is new.
    /// </summary>
    Task<DetectorState?> GetAsync(string deviceId, CancellationToken cancellationToken);

    /// <summary>
    /// Records the snapshot and last reading timestamp to persist with this unit of work.
    /// </summary>
    void Save(string deviceId, DetectorSnapshot snapshot, DateTimeOffset? lastReadingAt);
}
