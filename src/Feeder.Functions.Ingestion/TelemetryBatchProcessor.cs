using Azure.Messaging.EventHubs;
using Feeder.Application.Ingestion;
using Microsoft.Extensions.Logging;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Maps a telemetry batch, skips invalid CloudEvents, and calls
/// <see cref="ProcessTelemetryBatch"/> once with the valid readings.
/// Use-case failures propagate so Event Hubs retries the batch.
/// </summary>
public sealed class TelemetryBatchProcessor
{
    private readonly TelemetryEventMapper _mapper;
    private readonly ProcessTelemetryBatch _processTelemetryBatch;
    private readonly ILogger<TelemetryBatchProcessor> _logger;

    public TelemetryBatchProcessor(
        TelemetryEventMapper mapper,
        ProcessTelemetryBatch processTelemetryBatch,
        ILogger<TelemetryBatchProcessor> logger)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        ArgumentNullException.ThrowIfNull(processTelemetryBatch);
        ArgumentNullException.ThrowIfNull(logger);

        _mapper = mapper;
        _processTelemetryBatch = processTelemetryBatch;
        _logger = logger;
    }

    public async Task ProcessAsync(EventData[] events, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);

        var readings = new List<IncomingReading>(events.Length);
        var invalidCount = 0;

        foreach (var eventData in events)
        {
            var mapped = _mapper.Map(eventData.EventBody.ToString(), eventData.EnqueuedTime);
            switch (mapped.Outcome)
            {
                case TelemetryMapOutcome.Reading:
                    readings.Add(mapped.Reading!);
                    break;
                case TelemetryMapOutcome.Skipped:
                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        _logger.LogDebug(
                            "Skipped non-telemetry Event Hubs event with sequence number {SequenceNumber}.",
                            eventData.SequenceNumber);
                    }

                    break;
                default:
                    invalidCount++;
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning(
                            "Skipped invalid Event Hubs event with sequence number {SequenceNumber}.",
                            eventData.SequenceNumber);
                    }

                    break;
            }
        }

        if (invalidCount > 0 && _logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning(
                "Skipped {InvalidCount} invalid events in the Event Hubs batch.",
                invalidCount);
        }

        await _processTelemetryBatch.ExecuteAsync(readings, cancellationToken).ConfigureAwait(false);
    }
}
