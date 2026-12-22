using System.Globalization;

namespace Feeder.Simulator.Device;

/// <summary>
/// Contract telemetry payload (snake_case).
/// </summary>
public sealed record TelemetryPayload(long Ts, decimal WeightG, bool Stable, int Seq)
{
    /// <summary>
    /// JSON with weight formatted to one decimal place exactly as the firmware contract requires.
    /// </summary>
    public string ToContractJson()
    {
        var weight = WeightG.ToString("0.0", CultureInfo.InvariantCulture);
        var stable = Stable ? "true" : "false";
        return $$"""{"ts":{{Ts}},"weight_g":{{weight}},"stable":{{stable}},"seq":{{Seq}}}""";
    }
}
