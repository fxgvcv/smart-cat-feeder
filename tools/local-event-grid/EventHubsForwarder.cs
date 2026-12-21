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
internal sealed class EventHubsForwarder : IAsyncDisposable
{
    private readonly EventHubProducerClient _producer;
    private readonly ILogger<EventHubsForwarder> _logger;

    public EventHubsForwarder(IConfiguration configuration, ILogger<EventHubsForwarder> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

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

        _producer = new EventHubProducerClient(connectionString, eventHubName);
        _logger = logger;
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
                await _producer.SendAsync([eventData], options, cancellationToken).ConfigureAwait(false);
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
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(attempt, 5)), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    public ValueTask DisposeAsync() => _producer.DisposeAsync();
}
