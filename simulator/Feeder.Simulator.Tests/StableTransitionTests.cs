using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;
using Feeder.Simulator.Device;

namespace Feeder.Simulator.Tests;

public sealed class StableTransitionTests
{
    private static readonly DateTimeOffset Boot = DateTimeOffset.Parse("2026-12-21T16:00:00Z");

    [Fact]
    public void Clean_step_publishes_stable_true_immediately_after_unstable_settling()
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromHours(1));

        var baseline = emulator.ProcessSample(Boot, 300.0m);
        Assert.NotNull(baseline.Telemetry);
        Assert.True(baseline.Telemetry!.Stable);
        Assert.Equal(300.0m, baseline.Telemetry.WeightG);

        var step = emulator.ProcessSample(Boot.AddSeconds(1), 296.0m);
        Assert.NotNull(step.Telemetry);
        Assert.False(step.Telemetry!.Stable);
        Assert.Equal(296.0m, step.Telemetry.WeightG);

        var settled = emulator.ProcessSample(Boot.AddSeconds(2), 296.0m);
        Assert.NotNull(settled.Telemetry);
        Assert.True(settled.Telemetry!.Stable);
        Assert.Equal(296.0m, settled.Telemetry.WeightG);
        Assert.Equal(2, settled.Telemetry.Seq);
    }

    [Fact]
    public void Clean_meal_steps_without_jitter_feed_MealDetector_one_twelve_gram_meal()
    {
        // 300 → −4 g → −5 g → −3 g, one minute apart, then close after WindowSeconds.
        var thresholds = new DetectionThresholds();
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromSeconds(thresholds.WindowSeconds));
        var published = new List<TelemetryPayload>();

        void Sample(DateTimeOffset at, decimal weight)
        {
            var decision = emulator.ProcessSample(at, weight);
            if (decision.Telemetry is { } telemetry)
            {
                published.Add(telemetry);
            }
        }

        Sample(Boot, 300.0m);
        Sample(Boot.AddSeconds(1), 296.0m);
        Sample(Boot.AddSeconds(2), 296.0m);

        var secondDropAt = Boot.AddMinutes(1);
        Sample(secondDropAt, 291.0m);
        Sample(secondDropAt.AddSeconds(1), 291.0m);

        var thirdDropAt = Boot.AddMinutes(2);
        Sample(thirdDropAt, 288.0m);
        Sample(thirdDropAt.AddSeconds(1), 288.0m);

        var closeAt = thirdDropAt.AddSeconds(1 + thresholds.WindowSeconds);
        Sample(closeAt, 288.0m);

        var detector = new MealDetector("feeder-01", thresholds);
        var events = new List<FeedingEvent>();
        var seq = 0;
        foreach (var telemetry in published)
        {
            var reading = new WeightReading(
                "feeder-01",
                DateTimeOffset.FromUnixTimeMilliseconds(telemetry.Ts),
                telemetry.WeightG,
                telemetry.Stable,
                seq++);
            events.AddRange(detector.Process(reading));
        }

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(events));
        Assert.Equal(12.0m, meal.ConsumedGrams);
        Assert.Equal(Boot, meal.StartedAt);
        Assert.Equal(closeAt, meal.EndedAt);
    }
}
