using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;

namespace Feeder.Domain.Tests;

public sealed class MealDetectorTareTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DetectionThresholds Thresholds = new();

    [Fact]
    public void Stable_300g_then_near_zero_with_new_last_tare_ts_is_not_a_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));

        var tareEvents = Process(
            detector,
            Tared(T0.AddSeconds(10), 0.2m, sequence: 2, lastTareAt: T0.AddSeconds(9)));

        Assert.Empty(tareEvents);
        Assert.False(detector.ToSnapshot().MealOpen);

        var later = Process(
            detector,
            Tared(
                T0.AddSeconds(10 + Thresholds.WindowSeconds),
                0.2m,
                sequence: 3,
                lastTareAt: T0.AddSeconds(9)));
        Assert.Empty(later);
        Assert.False(detector.ToSnapshot().MealOpen);
    }

    [Fact]
    public void Same_jump_without_last_tare_ts_is_still_a_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));

        var openEvents = Process(detector, Stable(T0.AddSeconds(10), 0.2m, sequence: 2));
        Assert.Empty(openEvents);
        Assert.True(detector.ToSnapshot().MealOpen);

        var closeEvents = Process(
            detector,
            Stable(T0.AddSeconds(10 + Thresholds.WindowSeconds), 0.2m, sequence: 3));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(299.8m, meal.ConsumedGrams);
    }

    [Fact]
    public void Open_meal_plus_tare_closes_with_pre_tare_data_and_no_extra_event()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));
        Assert.Empty(Process(detector, Stable(T0.AddSeconds(10), 280.0m, sequence: 2)));
        Assert.True(detector.ToSnapshot().MealOpen);

        var tareAt = T0.AddSeconds(20);
        var events = Process(
            detector,
            Tared(tareAt, 0.1m, sequence: 3, lastTareAt: T0.AddSeconds(19)));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(T0.AddSeconds(10), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
        Assert.False(detector.ToSnapshot().MealOpen);
        Assert.Equal(T0.AddSeconds(19), detector.ToSnapshot().LastTareAt);
    }

    [Fact]
    public void Snapshot_keeps_LastTareAt()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));
        Process(detector, Tared(T0.AddSeconds(5), 0.0m, sequence: 2, lastTareAt: T0.AddSeconds(4)));

        var snapshot = detector.ToSnapshot();
        Assert.Equal(T0.AddSeconds(4), snapshot.LastTareAt);

        var restored = MealDetector.FromSnapshot(DeviceId, snapshot, Thresholds);
        Assert.Equal(T0.AddSeconds(4), restored.ToSnapshot().LastTareAt);
    }

    [Fact]
    public void Unstable_tare_reading_clears_the_window_and_is_not_a_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));

        var events = Process(
            detector,
            new WeightReading(
                DeviceId,
                T0.AddSeconds(10),
                0.2m,
                IsStable: false,
                Sequence: 2,
                LastTareAt: T0.AddSeconds(9)));

        Assert.Empty(events);
        Assert.False(detector.ToSnapshot().MealOpen);
        Assert.Empty(detector.ToSnapshot().Window);
        Assert.Equal(T0.AddSeconds(9), detector.ToSnapshot().LastTareAt);
    }

    private static MealDetector CreateDetector() => new(DeviceId, Thresholds);

    private static IReadOnlyList<FeedingEvent> Process(MealDetector detector, WeightReading reading) =>
        detector.Process(reading);

    private static WeightReading Stable(DateTimeOffset timestamp, decimal weightGrams, int sequence) =>
        new(DeviceId, timestamp, weightGrams, true, sequence);

    private static WeightReading Tared(
        DateTimeOffset timestamp,
        decimal weightGrams,
        int sequence,
        DateTimeOffset lastTareAt) =>
        new(DeviceId, timestamp, weightGrams, true, sequence, lastTareAt);
}
