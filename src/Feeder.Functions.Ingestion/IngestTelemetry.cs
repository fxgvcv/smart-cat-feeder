using Azure.Messaging.EventHubs;
using Microsoft.Azure.Functions.Worker;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Event Hubs trigger that ingests MQTT-routed CloudEvents from <c>feeder-telemetry</c>.
/// </summary>
public sealed class IngestTelemetry
{
    private readonly TelemetryBatchProcessor _processor;

    public IngestTelemetry(TelemetryBatchProcessor processor)
    {
        ArgumentNullException.ThrowIfNull(processor);
        _processor = processor;
    }

    [Function(nameof(IngestTelemetry))]
    public Task Run(
        [EventHubTrigger(
            "feeder-telemetry",
            ConsumerGroup = "ingestion",
            Connection = "EventHubConnection")]
        EventData[] events,
        CancellationToken cancellationToken) =>
        _processor.ProcessAsync(events, cancellationToken);
}
