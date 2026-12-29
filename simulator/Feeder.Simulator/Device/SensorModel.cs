using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Device;

/// <summary>
/// Turns scenario true weight into a measured sample: optional ±0.3 g noise, ±5 g while unstable.
/// Noise is a deterministic function of scenario second (not <see cref="Random"/>) so demos stay
/// reproducible and Sonar S2245 does not apply.
/// </summary>
public sealed class SensorModel
{
    public const decimal NoiseAmplitudeGrams = 0.3m;
    public const decimal UnstableAmplitudeGrams = 5.0m;

    private readonly bool _noise;
    private decimal _tareOffsetGrams;

    public SensorModel(bool noise)
    {
        _noise = noise;
    }

    /// <summary>
    /// Makes the current measured load read as approximately 0 g on later samples.
    /// </summary>
    public void Tare(decimal currentMeasuredGrams) => _tareOffsetGrams = currentMeasuredGrams;

    public MeasuredWeight Measure(WeightSegment segment, int scenarioSecond)
    {
        ArgumentNullException.ThrowIfNull(segment);

        var weight = segment.TrueWeightAt(scenarioSecond) - _tareOffsetGrams;
        if (segment.Unstable)
        {
            var sign = (scenarioSecond % 2 == 0) ? 1m : -1m;
            weight += sign * UnstableAmplitudeGrams;
            return new MeasuredWeight(RoundOneDecimal(weight), FromUnstablePeriod: true);
        }

        if (_noise)
        {
            // Deterministic ±NoiseAmplitudeGrams oscillation keyed by scenario second.
            var sign = (scenarioSecond % 2 == 0) ? 1m : -1m;
            weight += sign * NoiseAmplitudeGrams;
        }

        return new MeasuredWeight(RoundOneDecimal(weight), FromUnstablePeriod: false);
    }

    private static decimal RoundOneDecimal(decimal value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
