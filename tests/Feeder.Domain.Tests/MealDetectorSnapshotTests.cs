using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;

namespace Feeder.Domain.Tests;

public sealed class MealDetectorSnapshotTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DetectionThresholds Thresholds = new();

    [Fact]
    public void Snapshot_taken_mid_meal_then_restored_emits_the_same_events_as_one_detector()
    {
        WeightReading[] firstHalf =
        [
            Stable(T0, 200.0m, sequence: 1),
            Stable(T0.AddSeconds(5), 190.0m, sequence: 2),
            Stable(T0.AddSeconds(65), 175.0m, sequence: 3)
        ];
        WeightReading[] remaining =
        [
            Stable(T0.AddSeconds(65 + Thresholds.WindowSeconds), 175.0m, sequence: 4)
        ];

        var continuous = CreateDetector();
        var continuousEvents = ProcessAll(continuous, firstHalf.Concat(remaining));

        var original = CreateDetector();
        ProcessAll(original, firstHalf);
        var snapshot = original.ToSnapshot();
        Assert.True(snapshot.MealOpen);

        var restored = MealDetector.FromSnapshot(DeviceId, snapshot, Thresholds);
        var restoredEvents = ProcessAll(restored, remaining);

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(continuousEvents));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(25.0m, meal.ConsumedGrams);
        Assert.Equal(continuousEvents, restoredEvents);
    }

    [Fact]
    public void Snapshot_taken_while_idle_then_restored_emits_the_same_events_as_one_detector()
    {
        WeightReading[] firstHalf =
        [
            Stable(T0, 90.0m, sequence: 1),
            Stable(T0.AddMinutes(2), 87.0m, sequence: 2)
        ];
        WeightReading[] remaining =
        [
            Stable(T0.AddMinutes(4), 84.0m, sequence: 3),
            Stable(T0.AddMinutes(4).AddSeconds(Thresholds.WindowSeconds), 84.0m, sequence: 4)
        ];

        var continuous = CreateDetector();
        var continuousEvents = ProcessAll(continuous, firstHalf.Concat(remaining));

        var original = CreateDetector();
        ProcessAll(original, firstHalf);
        var snapshot = original.ToSnapshot();
        Assert.False(snapshot.MealOpen);

        var restored = MealDetector.FromSnapshot(DeviceId, snapshot, Thresholds);
        var restoredEvents = ProcessAll(restored, remaining);

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(continuousEvents));
        Assert.Equal(6.0m, meal.ConsumedGrams);
        Assert.Equal(continuousEvents, restoredEvents);
    }

    private static MealDetector CreateDetector() => new(DeviceId, Thresholds);

    private static List<FeedingEvent> ProcessAll(MealDetector detector, IEnumerable<WeightReading> readings)
    {
        var events = new List<FeedingEvent>();
        foreach (var reading in readings)
        {
            events.AddRange(detector.Process(reading));
        }

        return events;
    }

    private static WeightReading Stable(DateTimeOffset timestamp, decimal weightGrams, int sequence) =>
        new(DeviceId, timestamp, weightGrams, true, sequence);
}
