using Azure.Messaging.EventHubs;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Maps an Event Hubs batch, skips invalid CloudEvents, and calls
/// <see cref="ProcessTelemetryBatch"/> once with valid readings and
/// <see cref="RecordDeviceStatus"/> for each valid status.
/// Use-case failures propagate so Event Hubs retries the batch.
/// </summary>
public sealed class TelemetryBatchProcessor
{
    private readonly ProcessTelemetryBatch _processTelemetryBatch;
    private readonly RecordDeviceStatus _recordDeviceStatus;
    private readonly HandleTareResult _handleTareResult;
    private readonly ILogger<TelemetryBatchProcessor> _logger;

    public TelemetryBatchProcessor(
        ProcessTelemetryBatch processTelemetryBatch,
        RecordDeviceStatus recordDeviceStatus,
        HandleTareResult handleTareResult,
        ILogger<TelemetryBatchProcessor> logger)
    {
        ArgumentNullException.ThrowIfNull(processTelemetryBatch);
        ArgumentNullException.ThrowIfNull(recordDeviceStatus);
        ArgumentNullException.ThrowIfNull(handleTareResult);
        ArgumentNullException.ThrowIfNull(logger);

        _processTelemetryBatch = processTelemetryBatch;
        _recordDeviceStatus = recordDeviceStatus;
        _handleTareResult = handleTareResult;
        _logger = logger;
    }

    public async Task ProcessAsync(EventData[] events, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);

        var readings = new List<IncomingReading>(events.Length);
        var statuses = new List<DeviceStatus>();
        var tareResults = new List<IncomingTareResult>();
        var invalidCount = 0;

        foreach (var eventData in events)
        {
            var mapped = TelemetryEventMapper.Map(eventData.EventBody.ToString(), eventData.EnqueuedTime);
            switch (mapped.Outcome)
            {
                case TelemetryMapOutcome.Reading:
                    readings.Add(mapped.Reading!);
                    break;
                case TelemetryMapOutcome.Status:
                    statuses.Add(mapped.Status!);
                    break;
                case TelemetryMapOutcome.TareResult:
                    tareResults.Add(mapped.TareResult!);
                    break;
                case TelemetryMapOutcome.Skipped:
                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        _logger.LogDebug(
                            "Skipped non-ingestion Event Hubs event with sequence number {SequenceNumber}.",
                            eventData.SequenceNumber);
                    }

                    break;
                default:
                    invalidCount++;
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning(
                            "Skipped invalid Event Hubs event with sequence number {SequenceNumber}: {Reason}.",
                            eventData.SequenceNumber,
                            mapped.Reason);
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

        foreach (var status in statuses)
        {
            await _recordDeviceStatus
                .ExecuteAsync(status.DeviceId, status, status.LastSeenAt, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var tareResult in tareResults)
        {
            var outcome = await _handleTareResult
                .ExecuteAsync(
                    tareResult.DeviceId,
                    tareResult.RequestId,
                    tareResult.Ok,
                    tareResult.Timestamp,
                    tareResult.Error,
                    cancellationToken)
                .ConfigureAwait(false);

            if (outcome is HandleTareResultOutcome.UnknownRequest or HandleTareResultOutcome.DeviceMismatch
                && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(
                    "Ignored tare result for request {RequestId} on device {DeviceId}: {Outcome}.",
                    tareResult.RequestId,
                    tareResult.DeviceId,
                    outcome);
            }
        }
    }
}
