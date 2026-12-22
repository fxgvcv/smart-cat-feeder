using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;

namespace Feeder.Application.Ingestion;

/// <summary>
/// Ingests a mixed-device telemetry batch. Each device is one transaction:
/// skip redelivery, store clock-suspect readings without detecting, feed the rest
/// to that device's detector, then persist readings, events, and detector state together.
/// </summary>
public sealed class ProcessTelemetryBatch
{
    private readonly IDetectorStateRepository _detectorStates;
    private readonly IReadingRepository _readings;
    private readonly IFeedingEventRepository _feedingEvents;
    private readonly IUnitOfWork _unitOfWork;
    private readonly DetectionThresholds _thresholds;
    private readonly ProcessTelemetryBatchOptions _options;

    public ProcessTelemetryBatch(
        IDetectorStateRepository detectorStates,
        IReadingRepository readings,
        IFeedingEventRepository feedingEvents,
        IUnitOfWork unitOfWork,
        DetectionThresholds? thresholds = null,
        ProcessTelemetryBatchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(detectorStates);
        ArgumentNullException.ThrowIfNull(readings);
        ArgumentNullException.ThrowIfNull(feedingEvents);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        _detectorStates = detectorStates;
        _readings = readings;
        _feedingEvents = feedingEvents;
        _unitOfWork = unitOfWork;
        _thresholds = thresholds ?? new DetectionThresholds();
        _options = options ?? new ProcessTelemetryBatchOptions();
    }

    public DetectionThresholds Thresholds => _thresholds;

    public async Task ExecuteAsync(
        IReadOnlyList<IncomingReading> batch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);

        foreach (var deviceReadings in GroupByDevice(batch))
        {
            await ProcessDeviceAsync(deviceReadings.Key, deviceReadings.Value, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task ProcessDeviceAsync(
        string deviceId,
        List<IncomingReading> readings,
        CancellationToken cancellationToken)
    {
        var stored = await _detectorStates.GetAsync(deviceId, cancellationToken).ConfigureAwait(false);
        var detector = stored is null
            ? new MealDetector(deviceId, _thresholds)
            : MealDetector.FromSnapshot(deviceId, stored.Snapshot, _thresholds);
        var lastReadingAt = stored?.LastReadingAt;

        var ordered = readings
            .OrderBy(incoming => incoming.Reading.Timestamp)
            .ToList();

        var tolerance = TimeSpan.FromSeconds(_options.ClockSkewToleranceSeconds);
        var storedAnyReading = false;

        foreach (var incoming in ordered)
        {
            var reading = incoming.Reading;
            if (lastReadingAt is { } last && reading.Timestamp <= last)
            {
                continue;
            }

            var isClockSuspect = IsClockSuspect(reading.Timestamp, incoming.EnqueuedAt, tolerance);
            _readings.Add(reading, incoming.EnqueuedAt, isClockSuspect);
            storedAnyReading = true;

            if (isClockSuspect)
            {
                continue;
            }

            var events = detector.Process(reading);
            foreach (var feedingEvent in events)
            {
                _feedingEvents.Add(deviceId, feedingEvent);
            }

            lastReadingAt = reading.Timestamp;
        }

        if (!storedAnyReading)
        {
            return;
        }

        _detectorStates.Save(deviceId, detector.ToSnapshot(), lastReadingAt);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool IsClockSuspect(
        DateTimeOffset timestamp,
        DateTimeOffset enqueuedAt,
        TimeSpan tolerance)
    {
        if (timestamp > enqueuedAt + tolerance)
        {
            return true;
        }

        return enqueuedAt - timestamp > tolerance;
    }

    private static Dictionary<string, List<IncomingReading>> GroupByDevice(
        IReadOnlyList<IncomingReading> batch)
    {
        var byDevice = new Dictionary<string, List<IncomingReading>>(StringComparer.Ordinal);
        foreach (var incoming in batch)
        {
            ArgumentNullException.ThrowIfNull(incoming);
            ArgumentNullException.ThrowIfNull(incoming.Reading);

            var deviceId = incoming.Reading.DeviceId;
            if (!byDevice.TryGetValue(deviceId, out var list))
            {
                list = [];
                byDevice[deviceId] = list;
            }

            list.Add(incoming);
        }

        return byDevice;
    }
}
