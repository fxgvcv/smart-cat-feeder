using System.Globalization;

namespace Feeder.Simulator.Device;

/// <summary>
/// Contract status payload (snake_case). Last Will is online=false only.
/// </summary>
public sealed record StatusPayload(
    bool Online,
    long? Ts = null,
    string? Fw = null,
    int? UptimeS = null,
    int? Rssi = null,
    decimal? CalFactor = null,
    long? LastTareTs = null,
    bool? TimeSynced = null)
{
    public const string FirmwareVersion = "0.1.0+sim";
    public const decimal DefaultCalFactor = -7050.0m;
    public const int FakeRssi = -61;

    public static StatusPayload OnlineStatus(
        long tsMs,
        int uptimeSeconds,
        long lastTareTs = 0) =>
        new(
            Online: true,
            Ts: tsMs,
            Fw: FirmwareVersion,
            UptimeS: uptimeSeconds,
            Rssi: FakeRssi,
            CalFactor: DefaultCalFactor,
            LastTareTs: lastTareTs,
            TimeSynced: true);

    public static StatusPayload LastWill { get; } = new(Online: false);

    public string ToContractJson()
    {
        if (!Online)
        {
            return """{"online":false}""";
        }

        var cal = CalFactor!.Value.ToString("0.0", CultureInfo.InvariantCulture);
        return $$"""{"online":true,"ts":{{Ts}},"fw":"{{Fw}}","uptime_s":{{UptimeS}},"rssi":{{Rssi}},"cal_factor":{{cal}},"last_tare_ts":{{LastTareTs}},"time_synced":true}""";
    }
}
