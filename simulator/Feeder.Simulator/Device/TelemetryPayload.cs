using System.Globalization;

namespace Feeder.Simulator.Device;

/// <summary>
/// Contract telemetry payload (snake_case).
/// </summary>
public sealed record TelemetryPayload(long Ts, decimal WeightG, bool Stable, int Seq, long? LastTareTs = null)
{
    /// <summary>
    /// JSON with weight formatted to one decimal place exactly as the firmware contract requires.
    /// <c>last_tare_ts</c> is omitted until the device has been tared.
    /// </summary>
    public string ToContractJson()
    {
        var weight = WeightG.ToString("0.0", CultureInfo.InvariantCulture);
        var stable = Stable ? "true" : "false";
        if (LastTareTs is { } lastTareTs)
        {
            return $$"""{"ts":{{Ts}},"weight_g":{{weight}},"stable":{{stable}},"seq":{{Seq}},"last_tare_ts":{{lastTareTs}}}""";
        }

        return $$"""{"ts":{{Ts}},"weight_g":{{weight}},"stable":{{stable}},"seq":{{Seq}}}""";
    }
}
