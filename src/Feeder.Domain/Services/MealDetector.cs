using Feeder.Domain.Entities;
using Feeder.Domain.Events;

namespace Feeder.Domain.Services;

/// <summary>
/// Detects meals and refills for a single device from ordered telemetry readings.
/// Time comes only from <see cref="WeightReading.Timestamp"/>. There is no timer:
/// a meal ends only when a later reading confirms it.
/// The detector keeps stable readings from the last <see cref="DetectionThresholds.WindowSeconds"/>,
/// plus the most recent stable reading older than the window start: the weight in effect
/// at that instant, because the device sends only on change.
/// </summary>
public sealed class MealDetector
{
    private readonly string _deviceId;
    private readonly DetectionThresholds _thresholds;
    private readonly List<StableSample> _window = [];

    private DateTimeOffset? _lastProcessedAt;
    private DateTimeOffset? _lastTareAt;

    private bool _mealOpen;
    private DateTimeOffset _mealStartedAt;
    private decimal _mealStartGrams;
    private decimal _mealLowestGrams;
    private DateTimeOffset _lastDropAt;

    public MealDetector(string deviceId, DetectionThresholds? thresholds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        _deviceId = deviceId;
        _thresholds = thresholds ?? new DetectionThresholds();
    }

    public string DeviceId => _deviceId;

    public DetectionThresholds Thresholds => _thresholds;

    /// <summary>
    /// Copies the window, open-meal fields, and last processed timestamp.
    /// </summary>
    public DetectorSnapshot ToSnapshot()
    {
        var window = new DetectorWindowSample[_window.Count];
        for (var i = 0; i < _window.Count; i++)
        {
            var sample = _window[i];
            window[i] = new DetectorWindowSample(sample.Timestamp, sample.WeightGrams);
        }

        return new DetectorSnapshot(
            window,
            _mealOpen,
            _mealStartedAt,
            _mealStartGrams,
            _mealLowestGrams,
            _lastDropAt,
            _lastProcessedAt,
            _lastTareAt);
    }

    /// <summary>
    /// Rebuilds a detector for <paramref name="deviceId"/> from a snapshot taken earlier.
    /// </summary>
    public static MealDetector FromSnapshot(
        string deviceId,
        DetectorSnapshot snapshot,
        DetectionThresholds? thresholds = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.Window);

        var detector = new MealDetector(deviceId, thresholds);
        foreach (var sample in snapshot.Window)
        {
            detector._window.Add(new StableSample(sample.Timestamp, sample.WeightGrams));
        }

        detector._mealOpen = snapshot.MealOpen;
        detector._mealStartedAt = snapshot.MealStartedAt;
        detector._mealStartGrams = snapshot.MealStartGrams;
        detector._mealLowestGrams = snapshot.MealLowestGrams;
        detector._lastDropAt = snapshot.LastDropAt;
        detector._lastProcessedAt = snapshot.LastProcessedAt;
        detector._lastTareAt = snapshot.LastTareAt;
        return detector;
    }

    /// <summary>
    /// Applies one reading. Unstable readings are ignored after device and order checks.
    /// Returns zero, one, or two events (a meal closed by a refill, then the refill).
    /// </summary>
    public IReadOnlyList<FeedingEvent> Process(WeightReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        if (!string.Equals(reading.DeviceId, _deviceId, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Reading device '{reading.DeviceId}' does not match detector device '{_deviceId}'.",
                nameof(reading));
        }

        if (_lastProcessedAt is { } lastProcessed && reading.Timestamp < lastProcessed)
        {
            throw new ArgumentException(
                "Reading timestamp is older than the last processed reading. Ordering is the caller's job.",
                nameof(reading));
        }

        var previousProcessedAt = _lastProcessedAt;
        _lastProcessedAt = reading.Timestamp;

        if (IsNewerTare(reading.LastTareAt))
        {
            return ProcessTare(reading, previousProcessedAt);
        }

        if (!reading.IsStable)
        {
            return [];
        }

        AddToWindow(reading);

        return _mealOpen ? ProcessDuringMeal(reading) : ProcessIdle(reading);
    }

    private bool IsNewerTare(DateTimeOffset? lastTareAt) =>
        lastTareAt is { } tareAt && (_lastTareAt is null || tareAt > _lastTareAt);

    /// <summary>
    /// A newer <c>last_tare_ts</c> is a scale discontinuity, not a meal or refill.
    /// An open meal closes with pre-tare weights; the window resets to this reading.
    /// </summary>
    private IReadOnlyList<FeedingEvent> ProcessTare(
        WeightReading reading,
        DateTimeOffset? previousProcessedAt)
    {
        IReadOnlyList<FeedingEvent> events = [];
        if (_mealOpen)
        {
            var endedAt = LastStableTimestampBefore(reading) ?? previousProcessedAt ?? reading.Timestamp;
            events = [CloseMeal(endedAt)];
        }

        _lastTareAt = reading.LastTareAt;
        if (reading.IsStable)
        {
            ResetWindowTo(reading);
        }
        else
        {
            _window.Clear();
        }

        return events;
    }

    private DateTimeOffset? LastStableTimestampBefore(WeightReading reading)
    {
        DateTimeOffset? latest = null;
        foreach (var sample in _window)
        {
            if (sample.Timestamp < reading.Timestamp
                && (latest is null || sample.Timestamp > latest))
            {
                latest = sample.Timestamp;
            }
        }

        return latest;
    }

    private IReadOnlyList<FeedingEvent> ProcessIdle(WeightReading reading)
    {
        var highest = HighestInWindow();
        if (highest.WeightGrams - reading.WeightGrams >= _thresholds.MealMinDropGrams)
        {
            OpenMeal(reading, highest);
            return [];
        }

        var lowest = LowestWeightInWindow();
        var addedGrams = reading.WeightGrams - lowest;
        if (addedGrams >= _thresholds.RefillMinIncreaseGrams)
        {
            ResetWindowTo(reading);
            return [new FeedingEvent.Refill(reading.Timestamp, addedGrams)];
        }

        return [];
    }

    private IReadOnlyList<FeedingEvent> ProcessDuringMeal(WeightReading reading)
    {
        var lowestInWindow = LowestWeightInWindow();
        var addedGrams = reading.WeightGrams - lowestInWindow;
        if (addedGrams >= _thresholds.RefillMinIncreaseGrams)
        {
            var meal = CloseMeal(reading.Timestamp);
            ResetWindowTo(reading);
            return
            [
                meal,
                new FeedingEvent.Refill(reading.Timestamp, addedGrams)
            ];
        }

        if (_mealLowestGrams - reading.WeightGrams >= _thresholds.NoiseGrams)
        {
            _mealLowestGrams = reading.WeightGrams;
            _lastDropAt = reading.Timestamp;
            return [];
        }

        if (reading.Timestamp - _lastDropAt >= TimeSpan.FromSeconds(_thresholds.WindowSeconds))
        {
            var meal = CloseMeal(reading.Timestamp);
            ResetWindowTo(reading);
            return [meal];
        }

        return [];
    }

    private void OpenMeal(WeightReading reading, StableSample highest)
    {
        _mealOpen = true;
        _mealStartedAt = highest.Timestamp;
        _mealStartGrams = highest.WeightGrams;
        _mealLowestGrams = reading.WeightGrams;
        _lastDropAt = reading.Timestamp;
    }

    private FeedingEvent.Meal CloseMeal(DateTimeOffset endedAt)
    {
        _mealOpen = false;
        return new FeedingEvent.Meal(
            _mealStartedAt,
            endedAt,
            _mealStartGrams - _mealLowestGrams);
    }

    private void AddToWindow(WeightReading reading)
    {
        var windowStart = reading.Timestamp - TimeSpan.FromSeconds(_thresholds.WindowSeconds);

        // Weight is constant between sends. Keep the latest stable reading older
        // than the window start: it is the weight in effect at that instant.
        StableSample? inEffect = null;
        foreach (var sample in _window)
        {
            if (sample.Timestamp < windowStart
                && (inEffect is null || sample.Timestamp >= inEffect.Value.Timestamp))
            {
                inEffect = sample;
            }
        }

        _window.RemoveAll(sample => sample.Timestamp < windowStart);

        if (inEffect is { } held)
        {
            _window.Insert(0, held with { Timestamp = windowStart });
        }

        _window.Add(new StableSample(reading.Timestamp, reading.WeightGrams));
    }

    private void ResetWindowTo(WeightReading reading)
    {
        _window.Clear();
        _window.Add(new StableSample(reading.Timestamp, reading.WeightGrams));
    }

    private StableSample HighestInWindow()
    {
        var highest = _window[0];
        for (var i = 1; i < _window.Count; i++)
        {
            var sample = _window[i];
            if (sample.WeightGrams > highest.WeightGrams
                || (sample.WeightGrams == highest.WeightGrams && sample.Timestamp >= highest.Timestamp))
            {
                highest = sample;
            }
        }

        return highest;
    }

    private decimal LowestWeightInWindow()
    {
        var lowest = _window[0].WeightGrams;
        for (var i = 1; i < _window.Count; i++)
        {
            if (_window[i].WeightGrams < lowest)
            {
                lowest = _window[i].WeightGrams;
            }
        }

        return lowest;
    }

    private readonly record struct StableSample(DateTimeOffset Timestamp, decimal WeightGrams);
}
