using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Device;

/// <summary>
/// Turns scenario true weight into a measured sample: optional ±0.3 g noise, ±5 g while unstable.
/// </summary>
public sealed class SensorModel
{
    public const decimal NoiseAmplitudeGrams = 0.3m;
    public const decimal UnstableAmplitudeGrams = 5.0m;

    private readonly bool _noise;
    private readonly Random _random;

    public SensorModel(bool noise, int? seed = null)
    {
        _noise = noise;
        _random = seed is null ? new Random() : new Random(seed.Value);
    }

    public MeasuredWeight Measure(WeightSegment segment, int scenarioSecond)
    {
        ArgumentNullException.ThrowIfNull(segment);

        var weight = segment.TrueWeightAt(scenarioSecond);
        if (segment.Unstable)
        {
            // Deterministic oscillation so tests can assert stability without a fixed seed.
            var sign = (scenarioSecond % 2 == 0) ? 1m : -1m;
            weight += sign * UnstableAmplitudeGrams;
            return new MeasuredWeight(RoundOneDecimal(weight), FromUnstablePeriod: true);
        }

        if (_noise)
        {
            var delta = ((decimal)_random.NextDouble() * 2m - 1m) * NoiseAmplitudeGrams;
            weight += delta;
        }

        return new MeasuredWeight(RoundOneDecimal(weight), FromUnstablePeriod: false);
    }

    private static decimal RoundOneDecimal(decimal value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
