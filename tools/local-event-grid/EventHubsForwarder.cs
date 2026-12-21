using System.Text;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace LocalEventGrid;

/// <summary>
/// Sends CloudEvent envelopes to the Event Hubs emulator (or any Event Hub).
/// Partition key is the MQTT topic, matching the cloud subscription.
/// </summary>
internal sealed class EventHubsForwarder : IMqttEventForwarder, IAsyncDisposable
{
    private readonly IEventHubSend _sender;
    private readonly ILogger<EventHubsForwarder> _logger;
    private readonly Func<int, TimeSpan> _retryDelay;

    public EventHubsForwarder(IConfiguration configuration, ILogger<EventHubsForwarder> logger)
        : this(CreateSender(configuration), logger, DefaultRetryDelay)
    {
    }

    internal EventHubsForwarder(
        IEventHubSend sender,
        ILogger<EventHubsForwarder> logger,
        Func<int, TimeSpan>? retryDelay = null)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(logger);
        _sender = sender;
        _logger = logger;
        _retryDelay = retryDelay ?? DefaultRetryDelay;
    }

    public async Task SendAsync(string cloudEventJson, string partitionKey, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(cloudEventJson);
        ArgumentException.ThrowIfNullOrEmpty(partitionKey);

        var eventData = new EventData(Encoding.UTF8.GetBytes(cloudEventJson))
        {
            ContentType = "application/cloudevents+json"
        };

        var options = new SendEventOptions { PartitionKey = partitionKey };

        const int maxAttempts = 8;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await _sender.SendAsync([eventData], options, cancellationToken).ConfigureAwait(false);
                _logger.LogInformation(
                    "Forwarded MQTT topic {Topic} to Event Hubs with partition key {PartitionKey}.",
                    partitionKey,
                    partitionKey);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && ex is not OperationCanceledException)
            {
                _logger.LogWarning(
                    ex,
                    "Event Hubs send failed for {Topic} (attempt {Attempt}/{MaxAttempts}). Retrying.",
                    partitionKey,
                    attempt,
                    maxAttempts);
                await Task.Delay(_retryDelay(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public ValueTask DisposeAsync() => _sender.DisposeAsync();

    private static IEventHubSend CreateSender(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration["EVENTHUB_CONNECTION_STRING"]
            ?? configuration["EventHubs:ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "EVENTHUB_CONNECTION_STRING is required. Use the Event Hubs emulator connection string for local runs.");
        }

        var eventHubName = configuration["EVENTHUB_NAME"]
            ?? configuration["EventHubs:EventHubName"]
            ?? "feeder-telemetry";

        return new EventHubProducerSend(connectionString, eventHubName);
    }

    private static TimeSpan DefaultRetryDelay(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(attempt, 5));
}
