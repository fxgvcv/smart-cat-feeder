using Feeder.Domain.Events;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Stores meals and refills emitted by the detector.
/// </summary>
public interface IFeedingEventRepository
{
    void Add(string deviceId, FeedingEvent feedingEvent);
}
