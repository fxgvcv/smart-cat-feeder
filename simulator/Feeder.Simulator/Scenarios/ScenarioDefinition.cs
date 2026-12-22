namespace Feeder.Simulator.Scenarios;

/// <summary>
/// Named weight timeline and the cloud outcome the operator should expect.
/// </summary>
public sealed class ScenarioDefinition
{
    public ScenarioDefinition(
        string name,
        IReadOnlyList<WeightSegment> segments,
        string expectedCloudOutcome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedCloudOutcome);

        if (segments.Count == 0)
        {
            throw new ArgumentException("A scenario needs at least one segment.", nameof(segments));
        }

        Name = name;
        Segments = segments;
        ExpectedCloudOutcome = expectedCloudOutcome;
        DurationSeconds = segments.Max(segment => segment.StartSecond + segment.DurationSeconds);
    }

    public string Name { get; }

    public IReadOnlyList<WeightSegment> Segments { get; }

    public string ExpectedCloudOutcome { get; }

    public int DurationSeconds { get; }

    public WeightSegment SegmentAt(int scenarioSecond)
    {
        if (scenarioSecond < 0 || scenarioSecond >= DurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(scenarioSecond));
        }

        foreach (var segment in Segments)
        {
            if (scenarioSecond >= segment.StartSecond
                && scenarioSecond < segment.StartSecond + segment.DurationSeconds)
            {
                return segment;
            }
        }

        throw new InvalidOperationException(
            $"Scenario '{Name}' has a gap at scenario second {scenarioSecond}.");
    }

    public decimal TrueWeightAt(int scenarioSecond) => SegmentAt(scenarioSecond).TrueWeightAt(scenarioSecond);
}
