using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;

namespace Feeder.Domain.Tests;

public sealed class MealDetectorTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DetectionThresholds Thresholds = new();

    [Theory]
    [InlineData(4.9, false)]
    [InlineData(5.0, true)]
    public void Meal_opens_only_when_stable_drop_reaches_the_minimum(decimal dropGrams, bool expectMeal)
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 100.0m, sequence: 1));

        var openEvents = Process(detector, Stable(T0.AddSeconds(10), 100.0m - dropGrams, sequence: 2));
        Assert.Empty(openEvents);

        var closeEvents = Process(
            detector,
            Stable(T0.AddSeconds(10 + Thresholds.MealEndStableSeconds), 100.0m - dropGrams, sequence: 3));

        if (expectMeal)
        {
            var meal = Assert.Single(closeEvents);
            var detected = Assert.IsType<FeedingEvent.Meal>(meal);
            Assert.Equal(T0.AddSeconds(10), detected.StartedAt);
            Assert.Equal(T0.AddSeconds(10 + Thresholds.MealEndStableSeconds), detected.EndedAt);
            Assert.Equal(dropGrams, detected.ConsumedGrams);
        }
        else
        {
            Assert.Empty(closeEvents);
        }
    }

    [Fact]
    public void Meal_in_two_bites_is_one_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 200.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(5), 190.0m, sequence: 2));
        Process(detector, Stable(T0.AddSeconds(20), 175.0m, sequence: 3));

        var events = Process(
            detector,
            Stable(T0.AddSeconds(20 + Thresholds.MealEndStableSeconds), 175.0m, sequence: 4));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0.AddSeconds(5), meal.StartedAt);
        Assert.Equal(T0.AddSeconds(20 + Thresholds.MealEndStableSeconds), meal.EndedAt);
        Assert.Equal(25.0m, meal.ConsumedGrams);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void Meal_closes_only_when_a_reading_arrives_at_least_sixty_seconds_after_the_last_drop(
        int secondsAfterLastDrop,
        bool expectClosed)
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 150.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(8), 140.0m, sequence: 2));

        var events = Process(
            detector,
            Stable(T0.AddSeconds(8 + secondsAfterLastDrop), 140.0m, sequence: 3));

        if (expectClosed)
        {
            var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
            Assert.Equal(10.0m, meal.ConsumedGrams);
            Assert.Equal(T0.AddSeconds(8 + secondsAfterLastDrop), meal.EndedAt);
        }
        else
        {
            Assert.Empty(events);
        }
    }

    [Fact]
    public void Heartbeat_five_minutes_later_closes_the_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 180.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(12), 160.0m, sequence: 2));

        var events = Process(detector, Stable(T0.AddMinutes(5).AddSeconds(12), 160.0m, sequence: 3));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0.AddSeconds(12), meal.StartedAt);
        Assert.Equal(T0.AddMinutes(5).AddSeconds(12), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
    }

    [Fact]
    public void Unstable_readings_in_the_middle_are_ignored()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 120.0m, sequence: 1));
        Assert.Empty(Process(detector, Unstable(T0.AddSeconds(3), 90.0m, sequence: 2)));

        var afterUnstableDrop = Process(detector, Stable(T0.AddSeconds(6), 110.0m, sequence: 3));
        Assert.Empty(afterUnstableDrop);

        Assert.Empty(Process(detector, Unstable(T0.AddSeconds(20), 50.0m, sequence: 4)));

        var closeEvents = Process(
            detector,
            Stable(T0.AddSeconds(6 + Thresholds.MealEndStableSeconds), 110.0m, sequence: 5));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
        Assert.Equal(T0.AddSeconds(6), meal.StartedAt);
        Assert.Equal(10.0m, meal.ConsumedGrams);
    }

    [Theory]
    [InlineData(4.9, false)]
    [InlineData(5.0, true)]
    public void Refill_emits_only_when_stable_increase_reaches_the_minimum(decimal increaseGrams, bool expectRefill)
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 80.0m, sequence: 1));

        var events = Process(detector, Stable(T0.AddSeconds(15), 80.0m + increaseGrams, sequence: 2));

        if (expectRefill)
        {
            var refill = Assert.IsType<FeedingEvent.Refill>(Assert.Single(events));
            Assert.Equal(T0.AddSeconds(15), refill.At);
            Assert.Equal(increaseGrams, refill.AddedGrams);
        }
        else
        {
            Assert.Empty(events);
        }
    }

    [Fact]
    public void Refill_during_an_open_meal_closes_the_meal_first()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 300.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(4), 280.0m, sequence: 2));

        var events = Process(detector, Stable(T0.AddSeconds(30), 340.0m, sequence: 3));

        Assert.Equal(2, events.Count);
        var meal = Assert.IsType<FeedingEvent.Meal>(events[0]);
        var refill = Assert.IsType<FeedingEvent.Refill>(events[1]);
        Assert.Equal(T0.AddSeconds(4), meal.StartedAt);
        Assert.Equal(T0.AddSeconds(30), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
        Assert.Equal(T0.AddSeconds(30), refill.At);
        Assert.Equal(60.0m, refill.AddedGrams);
    }

    [Fact]
    public void Slow_drift_of_three_gram_steps_two_hours_apart_is_not_a_meal()
    {
        var detector = CreateDetector();
        var weight = 250.0m;
        Process(detector, Stable(T0, weight, sequence: 1));

        for (var step = 1; step <= 4; step++)
        {
            weight -= Thresholds.DeviceMinChangeGrams;
            var events = Process(detector, Stable(T0.AddHours(2 * step), weight, sequence: step + 1));
            Assert.Empty(events);
        }
    }

    [Fact]
    public void Two_three_gram_nibbles_ten_minutes_apart_are_not_a_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 90.0m, sequence: 1));

        Assert.Empty(Process(detector, Stable(T0.AddMinutes(10), 87.0m, sequence: 2)));
        Assert.Empty(Process(detector, Stable(T0.AddMinutes(20), 84.0m, sequence: 3)));
    }

    [Fact]
    public void Reading_from_another_device_throws()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 100.0m, sequence: 1));

        var other = new WeightReading("feeder-02", T0.AddSeconds(5), 90.0m, true, 2);
        var ex = Assert.Throws<ArgumentException>(() => detector.Process(other));
        Assert.Equal("reading", ex.ParamName);
    }

    [Fact]
    public void Out_of_order_timestamp_throws()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 100.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(10), 100.0m, sequence: 2));

        var older = Stable(T0.AddSeconds(9), 95.0m, sequence: 3);
        var ex = Assert.Throws<ArgumentException>(() => detector.Process(older));
        Assert.Equal("reading", ex.ParamName);
    }

    private static MealDetector CreateDetector() => new(DeviceId, Thresholds);

    private static IReadOnlyList<FeedingEvent> Process(MealDetector detector, WeightReading reading) =>
        detector.Process(reading);

    private static WeightReading Stable(DateTimeOffset timestamp, decimal weightGrams, int sequence) =>
        new(DeviceId, timestamp, weightGrams, true, sequence);

    private static WeightReading Unstable(DateTimeOffset timestamp, decimal weightGrams, int sequence) =>
        new(DeviceId, timestamp, weightGrams, false, sequence);
}
