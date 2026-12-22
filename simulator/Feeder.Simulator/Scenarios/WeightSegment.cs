namespace Feeder.Simulator.Scenarios;

/// <summary>
/// One plateau or linear ramp in a scenario timeline (scenario seconds, not wall clock).
/// When <see cref="StartWeightGrams"/> is set, weight ramps from that value to
/// <see cref="EndWeightGrams"/> across the segment (1 g steps stay stable under firmware rules).
/// </summary>
public sealed record WeightSegment(
    int StartSecond,
    int DurationSeconds,
    decimal EndWeightGrams,
    decimal? StartWeightGrams = null,
    bool Unstable = false)
{
    public decimal TrueWeightAt(int scenarioSecond)
    {
        if (scenarioSecond < StartSecond
            || scenarioSecond >= StartSecond + DurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(scenarioSecond));
        }

        if (StartWeightGrams is null || DurationSeconds <= 1)
        {
            return EndWeightGrams;
        }

        var offset = scenarioSecond - StartSecond;
        var progress = (decimal)offset / (DurationSeconds - 1);
        return StartWeightGrams.Value + (EndWeightGrams - StartWeightGrams.Value) * progress;
    }
}
