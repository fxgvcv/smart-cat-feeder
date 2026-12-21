using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;

namespace LocalEventGrid;

/// <summary>
/// Sends Event Hubs messages. Tests substitute a fake; production uses the SDK client.
/// </summary>
internal interface IEventHubSend : IAsyncDisposable
{
    Task SendAsync(
        IReadOnlyList<EventData> events,
        SendEventOptions options,
        CancellationToken cancellationToken);
}
