using Feeder.Domain.Entities;
using Feeder.Domain.Events;

namespace Feeder.Domain.Services;

/// <summary>
/// Detects meals and refills for a single device from ordered telemetry readings.
/// Time comes only from <see cref="WeightReading.Timestamp"/>. There is no timer:
/// a meal ends only when a later reading confirms it.
/// </summary>
public sealed class MealDetector
{
    private readonly string _deviceId;
    private readonly DetectionThresholds _thresholds;

    private DateTimeOffset? _lastProcessedAt;
    private decimal? _baselineGrams;
    private decimal? _lastStableGrams;

    private bool _mealOpen;
    private DateTimeOffset _mealStartedAt;
    private decimal _mealStartGrams;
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

        _lastProcessedAt = reading.Timestamp;

        if (!reading.IsStable)
        {
            return [];
        }

        if (_baselineGrams is null)
        {
            AcceptStableBaseline(reading);
            return [];
        }

        return _mealOpen ? ProcessDuringMeal(reading) : ProcessIdle(reading);
    }

    private IReadOnlyList<FeedingEvent> ProcessIdle(WeightReading reading)
    {
        var baseline = _baselineGrams!.Value;
        var drop = baseline - reading.WeightGrams;
        var increase = reading.WeightGrams - baseline;

        if (drop >= _thresholds.MealMinDropGrams)
        {
            OpenMeal(reading, baseline);
            return [];
        }

        if (increase >= _thresholds.RefillMinIncreaseGrams)
        {
            AcceptStableBaseline(reading);
            return [new FeedingEvent.Refill(reading.Timestamp, increase)];
        }

        AcceptStableBaseline(reading);
        return [];
    }

    private IReadOnlyList<FeedingEvent> ProcessDuringMeal(WeightReading reading)
    {
        var currentWeight = _lastStableGrams!.Value;
        var increase = reading.WeightGrams - currentWeight;

        if (increase >= _thresholds.RefillMinIncreaseGrams)
        {
            var meal = CloseMeal(endedAt: reading.Timestamp, endWeightGrams: currentWeight);
            AcceptStableBaseline(reading);
            return
            [
                meal,
                new FeedingEvent.Refill(reading.Timestamp, increase)
            ];
        }

        if (reading.WeightGrams < currentWeight)
        {
            _lastDropAt = reading.Timestamp;
            RememberStable(reading);
            return [];
        }

        var elapsed = reading.Timestamp - _lastDropAt;
        var difference = Math.Abs(reading.WeightGrams - currentWeight);
        if (elapsed >= TimeSpan.FromSeconds(_thresholds.MealEndStableSeconds)
            && difference < _thresholds.DeviceMinChangeGrams)
        {
            var meal = CloseMeal(endedAt: reading.Timestamp, endWeightGrams: reading.WeightGrams);
            AcceptStableBaseline(reading);
            return [meal];
        }

        RememberStable(reading);
        return [];
    }

    private void OpenMeal(WeightReading reading, decimal startGrams)
    {
        _mealOpen = true;
        _mealStartedAt = reading.Timestamp;
        _mealStartGrams = startGrams;
        _lastDropAt = reading.Timestamp;
        RememberStable(reading);
    }

    private FeedingEvent.Meal CloseMeal(DateTimeOffset endedAt, decimal endWeightGrams)
    {
        _mealOpen = false;
        return new FeedingEvent.Meal(
            _mealStartedAt,
            endedAt,
            _mealStartGrams - endWeightGrams);
    }

    private void AcceptStableBaseline(WeightReading reading)
    {
        _baselineGrams = reading.WeightGrams;
        RememberStable(reading);
    }

    private void RememberStable(WeightReading reading)
    {
        _lastStableGrams = reading.WeightGrams;
    }
}
