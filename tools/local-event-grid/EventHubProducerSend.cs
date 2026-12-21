using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;

namespace LocalEventGrid;

/// <summary>
/// <see cref="IEventHubSend"/> adapter over <see cref="EventHubProducerClient"/>.
/// </summary>
internal sealed class EventHubProducerSend : IEventHubSend
{
    private readonly EventHubProducerClient _producer;

    public EventHubProducerSend(string connectionString, string eventHubName)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionString);
        ArgumentException.ThrowIfNullOrEmpty(eventHubName);
        _producer = new EventHubProducerClient(connectionString, eventHubName);
    }

    public Task SendAsync(
        IReadOnlyList<EventData> events,
        SendEventOptions options,
        CancellationToken cancellationToken) =>
        _producer.SendAsync(events, options, cancellationToken);

    public ValueTask DisposeAsync() => _producer.DisposeAsync();
}
