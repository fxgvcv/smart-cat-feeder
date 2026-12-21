namespace Feeder.Simulator.Scenarios;

/// <summary>
/// Built-in scenarios. Durations are scenario seconds; wall time is duration / --speed.
/// Meal and refill ramps change about 1 g per sample so telemetry stays stable and still
/// crosses the 3 g publish delta (firmware does not re-publish a settled weight until heartbeat).
/// </summary>
public static class ScenarioCatalog
{
    public static ScenarioDefinition Get(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim().ToLowerInvariant() switch
        {
            "idle" => Idle(),
            "meal" => Meal(),
            "nibbles" => Nibbles(),
            "refill" => Refill(),
            "day" => Day(),
            _ => throw new CliUsageException(
                $"Unknown scenario '{name}'. Choose idle, meal, nibbles, refill, or day.")
        };
    }

    public static IReadOnlyList<string> Names { get; } = ["idle", "meal", "nibbles", "refill", "day"];

    /// <summary>
    /// Constant bowl weight; only heartbeat telemetry should publish after the first sample.
    /// </summary>
    public static ScenarioDefinition Idle() =>
        new(
            "idle",
            [
                new WeightSegment(0, 360, 300.0m)
            ],
            "Cloud should store Readings (first sample + heartbeats). No new Meals. DetectorStates updated for feeder-01.");

    /// <summary>
    /// Three ~4 g drops (~12 g total) inside the detection window, then idle long enough to close.
    /// </summary>
    public static ScenarioDefinition Meal() =>
        new(
            "meal",
            [
                new WeightSegment(0, 30, 200.0m),
                new WeightSegment(30, 5, 196.0m, StartWeightGrams: 200.0m),
                new WeightSegment(35, 55, 196.0m),
                new WeightSegment(90, 5, 192.0m, StartWeightGrams: 196.0m),
                new WeightSegment(95, 55, 192.0m),
                new WeightSegment(150, 5, 188.0m, StartWeightGrams: 192.0m),
                new WeightSegment(155, 320, 188.0m)
            ],
            "Cloud should record one Meal for feeder-01 with ConsumedGrams ≈ 12. DetectorStates.LastReadingAt advanced.");

    /// <summary>
    /// Two 3 g drops more than a default window apart — accepted loss, no meal.
    /// </summary>
    public static ScenarioDefinition Nibbles() =>
        new(
            "nibbles",
            [
                new WeightSegment(0, 30, 90.0m),
                new WeightSegment(30, 4, 87.0m, StartWeightGrams: 90.0m),
                new WeightSegment(34, 311, 87.0m),
                new WeightSegment(345, 4, 84.0m, StartWeightGrams: 87.0m),
                new WeightSegment(349, 321, 84.0m)
            ],
            "Cloud should store Readings. No Meals (nibbles are more than WindowSeconds apart). DetectorStates updated.");

    /// <summary>
    /// Bowl refilled by ~50 g (ramp stays stable and publishes as weight rises).
    /// </summary>
    public static ScenarioDefinition Refill() =>
        new(
            "refill",
            [
                new WeightSegment(0, 30, 150.0m),
                new WeightSegment(30, 10, 200.0m, StartWeightGrams: 150.0m),
                new WeightSegment(40, 55, 200.0m)
            ],
            "Cloud should record one Refill for feeder-01 with AddedGrams ≈ 50. DetectorStates updated.");

    /// <summary>
    /// Longer day: idle, a ~12 g meal, idle, a ~50 g refill. Includes a short unstable bump.
    /// </summary>
    public static ScenarioDefinition Day() =>
        new(
            "day",
            [
                new WeightSegment(0, 60, 200.0m),
                new WeightSegment(60, 5, 196.0m, StartWeightGrams: 200.0m),
                new WeightSegment(65, 55, 196.0m),
                new WeightSegment(120, 5, 192.0m, StartWeightGrams: 196.0m),
                new WeightSegment(125, 55, 192.0m),
                new WeightSegment(180, 5, 188.0m, StartWeightGrams: 192.0m),
                new WeightSegment(185, 300, 188.0m),
                new WeightSegment(485, 3, 188.0m, Unstable: true),
                new WeightSegment(488, 17, 188.0m),
                new WeightSegment(505, 10, 238.0m, StartWeightGrams: 188.0m),
                new WeightSegment(515, 60, 238.0m)
            ],
            "Cloud should record one Meal (~12 g) then one Refill (~50 g) for feeder-01.");
}
