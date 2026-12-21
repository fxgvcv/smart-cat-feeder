using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;

namespace Feeder.Domain.Tests;

public sealed class MealDetectorTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DateTimeOffset ClockDay = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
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
            Stable(T0.AddSeconds(10 + Thresholds.WindowSeconds), 100.0m - dropGrams, sequence: 3));

        if (expectMeal)
        {
            var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
            Assert.Equal(T0, meal.StartedAt);
            Assert.Equal(T0.AddSeconds(10 + Thresholds.WindowSeconds), meal.EndedAt);
            Assert.Equal(dropGrams, meal.ConsumedGrams);
        }
        else
        {
            Assert.Empty(closeEvents);
        }
    }

    [Fact]
    public void Two_three_gram_nibbles_two_minutes_apart_are_one_meal_of_six_grams()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 90.0m, sequence: 1));
        Assert.Empty(Process(detector, Stable(T0.AddMinutes(2), 87.0m, sequence: 2)));

        var openEvents = Process(detector, Stable(T0.AddMinutes(4), 84.0m, sequence: 3));
        Assert.Empty(openEvents);

        var closeEvents = Process(
            detector,
            Stable(T0.AddMinutes(4).AddSeconds(Thresholds.WindowSeconds), 84.0m, sequence: 4));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(6.0m, meal.ConsumedGrams);
    }

    [Fact]
    public void Two_three_gram_nibbles_across_a_five_minute_clock_boundary_are_still_one_meal()
    {
        var detector = CreateDetector();
        var baselineAt = ClockDay;
        var firstNibbleAt = ClockDay.AddMinutes(4);
        var secondNibbleAt = ClockDay.AddMinutes(6);

        Process(detector, Stable(baselineAt, 300.0m, sequence: 1));
        Assert.Empty(Process(detector, Stable(firstNibbleAt, 297.0m, sequence: 2)));
        Assert.Empty(Process(detector, Stable(secondNibbleAt, 294.0m, sequence: 3)));

        var closeEvents = Process(
            detector,
            Stable(secondNibbleAt.AddSeconds(Thresholds.WindowSeconds), 294.0m, sequence: 4));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
        Assert.Equal(ClockDay.AddMinutes(1), meal.StartedAt);
        Assert.Equal(6.0m, meal.ConsumedGrams);
    }

    [Fact]
    public void Two_three_gram_nibbles_ten_minutes_apart_are_not_a_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 90.0m, sequence: 1));

        Assert.Empty(Process(detector, Stable(T0.AddMinutes(10), 87.0m, sequence: 2)));
        Assert.Empty(Process(detector, Stable(T0.AddMinutes(20), 84.0m, sequence: 3)));
        Assert.Empty(Process(
            detector,
            Stable(T0.AddMinutes(20).AddSeconds(Thresholds.WindowSeconds), 84.0m, sequence: 4)));
    }

    [Fact]
    public void Meal_in_two_bites_with_a_one_minute_pause_is_one_meal()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 200.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(5), 190.0m, sequence: 2));
        Process(detector, Stable(T0.AddSeconds(65), 175.0m, sequence: 3));

        var events = Process(
            detector,
            Stable(T0.AddSeconds(65 + Thresholds.WindowSeconds), 175.0m, sequence: 4));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(T0.AddSeconds(65 + Thresholds.WindowSeconds), meal.EndedAt);
        Assert.Equal(25.0m, meal.ConsumedGrams);
    }

    [Fact]
    public void Heartbeat_with_noise_closes_the_meal_at_the_first_reading_five_minutes_after_the_last_drop()
    {
        var detector = CreateDetector();
        var dropAt = T0.AddSeconds(12);
        Process(detector, Stable(T0, 180.0m, sequence: 1));
        Process(detector, Stable(dropAt, 160.0m, sequence: 2));

        Assert.Empty(Process(detector, Stable(dropAt.AddMinutes(2), 159.8m, sequence: 3)));

        var events = Process(detector, Stable(dropAt.AddSeconds(Thresholds.WindowSeconds), 159.7m, sequence: 4));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(dropAt.AddSeconds(Thresholds.WindowSeconds), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
    }

    [Fact]
    public void Stable_reading_three_grams_lower_during_the_meal_extends_it()
    {
        var detector = CreateDetector();
        var firstDropAt = T0.AddSeconds(8);
        var secondDropAt = firstDropAt.AddMinutes(1);
        Process(detector, Stable(T0, 180.0m, sequence: 1));
        Process(detector, Stable(firstDropAt, 160.0m, sequence: 2));

        Assert.Empty(Process(detector, Stable(secondDropAt, 157.0m, sequence: 3)));
        Assert.Empty(Process(
            detector,
            Stable(secondDropAt.AddSeconds(Thresholds.WindowSeconds - 1), 157.0m, sequence: 4)));

        var events = Process(
            detector,
            Stable(secondDropAt.AddSeconds(Thresholds.WindowSeconds), 157.0m, sequence: 5));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(secondDropAt.AddSeconds(Thresholds.WindowSeconds), meal.EndedAt);
        Assert.Equal(23.0m, meal.ConsumedGrams);
    }

    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void Meal_closes_only_when_a_reading_arrives_at_least_five_minutes_after_the_last_drop(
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
    public void Unstable_readings_in_the_middle_are_ignored()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 120.0m, sequence: 1));
        Assert.Empty(Process(detector, Unstable(T0.AddSeconds(3), 90.0m, sequence: 2)));

        Assert.Empty(Process(detector, Stable(T0.AddSeconds(6), 110.0m, sequence: 3)));
        Assert.Empty(Process(detector, Unstable(T0.AddSeconds(20), 50.0m, sequence: 4)));

        var closeEvents = Process(
            detector,
            Stable(T0.AddSeconds(6 + Thresholds.WindowSeconds), 110.0m, sequence: 5));

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));
        Assert.Equal(T0, meal.StartedAt);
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
        Assert.Equal(T0, meal.StartedAt);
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
            weight -= Thresholds.NoiseGrams;
            var events = Process(detector, Stable(T0.AddHours(2 * step), weight, sequence: step + 1));
            Assert.Empty(events);
        }
    }

    [Fact]
    public void After_a_meal_closes_the_same_drop_is_not_detected_again()
    {
        var detector = CreateDetector();
        Process(detector, Stable(T0, 100.0m, sequence: 1));
        Process(detector, Stable(T0.AddSeconds(10), 90.0m, sequence: 2));

        var closeAt = T0.AddSeconds(10 + Thresholds.WindowSeconds);
        var closeEvents = Process(detector, Stable(closeAt, 90.0m, sequence: 3));
        Assert.IsType<FeedingEvent.Meal>(Assert.Single(closeEvents));

        Assert.Empty(Process(detector, Stable(closeAt.AddSeconds(30), 90.0m, sequence: 4)));
        Assert.Empty(Process(detector, Stable(closeAt.AddMinutes(2), 90.0m, sequence: 5)));
        Assert.Empty(Process(
            detector,
            Stable(closeAt.AddMinutes(2).AddSeconds(Thresholds.WindowSeconds), 90.0m, sequence: 6)));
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
