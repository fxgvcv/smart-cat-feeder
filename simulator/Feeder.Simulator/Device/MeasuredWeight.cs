namespace Feeder.Simulator.Device;

/// <summary>
/// Weight after optional noise or unstable oscillation is applied to the scenario's true weight.
/// </summary>
public readonly record struct MeasuredWeight(decimal Grams, bool FromUnstablePeriod);
