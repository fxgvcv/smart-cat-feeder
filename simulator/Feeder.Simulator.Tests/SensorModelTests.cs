using Feeder.Simulator.Device;
using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Tests;

public sealed class SensorModelTests
{
    [Fact]
    public void Unstable_period_applies_plus_or_minus_five_grams()
    {
        var sensor = new SensorModel(noise: false);
        var segment = new WeightSegment(10, 2, 100.0m, Unstable: true);

        var even = sensor.Measure(segment, 10);
        var odd = sensor.Measure(segment, 11);

        Assert.True(even.FromUnstablePeriod);
        Assert.True(odd.FromUnstablePeriod);
        Assert.Equal(105.0m, even.Grams);
        Assert.Equal(95.0m, odd.Grams);
    }

    [Fact]
    public void Noise_applies_deterministic_plus_or_minus_point_three_grams()
    {
        var sensor = new SensorModel(noise: true);
        var segment = new WeightSegment(0, 2, 200.0m);

        Assert.Equal(200.3m, sensor.Measure(segment, 0).Grams);
        Assert.Equal(199.7m, sensor.Measure(segment, 1).Grams);
        Assert.False(sensor.Measure(segment, 0).FromUnstablePeriod);
    }

    [Fact]
    public void Without_noise_returns_true_weight()
    {
        var sensor = new SensorModel(noise: false);
        var segment = new WeightSegment(0, 1, 150.5m);
        var measured = sensor.Measure(segment, 0);
        Assert.Equal(150.5m, measured.Grams);
        Assert.False(measured.FromUnstablePeriod);
    }

    [Fact]
    public void Tare_makes_the_current_load_read_as_zero()
    {
        var sensor = new SensorModel(noise: false);
        var segment = new WeightSegment(0, 1, 300.0m);
        Assert.Equal(300.0m, sensor.Measure(segment, 0).Grams);

        sensor.Tare(300.0m);

        Assert.Equal(0.0m, sensor.Measure(segment, 0).Grams);
    }
}
