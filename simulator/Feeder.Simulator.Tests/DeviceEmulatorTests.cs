using Feeder.Simulator.Device;
using Microsoft.Extensions.Time.Testing;

namespace Feeder.Simulator.Tests;

public sealed class DeviceEmulatorTests
{
    private static readonly DateTimeOffset Boot = DateTimeOffset.Parse("2026-12-21T12:00:00Z");

    [Theory]
    [InlineData(2.9, false)]
    [InlineData(3.0, true)]
    public void Publishes_only_when_delta_from_last_published_reaches_three_grams(
        decimal deltaGrams,
        bool expectPublish)
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromMinutes(5));
        var first = emulator.ProcessSample(Boot, 100.0m);
        Assert.NotNull(first.Telemetry);
        Assert.Equal(0, first.Telemetry!.Seq);

        var second = emulator.ProcessSample(Boot.AddSeconds(1), 100.0m + deltaGrams);
        if (expectPublish)
        {
            Assert.NotNull(second.Telemetry);
            Assert.Equal(1, second.Telemetry!.Seq);
            Assert.Equal(100.0m + deltaGrams, second.Telemetry.WeightG);
        }
        else
        {
            Assert.Null(second.Telemetry);
        }
    }

    [Fact]
    public void Heartbeat_publishes_when_weight_is_unchanged()
    {
        var heartbeat = TimeSpan.FromSeconds(10);
        var emulator = new DeviceEmulator(Boot, heartbeat);
        Assert.NotNull(emulator.ProcessSample(Boot, 200.0m).Telemetry);

        Assert.Null(emulator.ProcessSample(Boot.AddSeconds(9), 200.0m).Telemetry);

        var heartbeatPublish = emulator.ProcessSample(Boot.AddSeconds(10), 200.0m);
        Assert.NotNull(heartbeatPublish.Telemetry);
        Assert.Equal(1, heartbeatPublish.Telemetry!.Seq);
        Assert.Equal(200.0m, heartbeatPublish.Telemetry.WeightG);
        Assert.True(heartbeatPublish.Telemetry.Stable);
    }

    [Fact]
    public void Sequence_starts_at_zero_and_increments_per_publish()
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromHours(1));
        Assert.Equal(0, emulator.ProcessSample(Boot, 100.0m).Telemetry!.Seq);
        Assert.Equal(1, emulator.ProcessSample(Boot.AddSeconds(1), 110.0m).Telemetry!.Seq);
        Assert.Equal(2, emulator.ProcessSample(Boot.AddSeconds(2), 120.0m).Telemetry!.Seq);
        Assert.Equal(3, emulator.NextSequence);
    }

    [Theory]
    [InlineData(1.9, true)]
    [InlineData(2.0, false)]
    public void Stable_is_true_only_when_delta_from_previous_sample_is_below_two_grams(
        decimal deltaGrams,
        bool expectStable)
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromHours(1));
        emulator.ProcessSample(Boot, 100.0m);

        var decision = emulator.ProcessSample(Boot.AddSeconds(1), 100.0m + deltaGrams);
        // Force publish with a large enough move from last published when delta is 1.9:
        // last published is 100; 101.9 delta is 1.9 < 3 so no publish — use heartbeat path instead.
        Assert.Null(decision.Telemetry);

        var withHeartbeat = new DeviceEmulator(Boot, TimeSpan.FromSeconds(1));
        withHeartbeat.ProcessSample(Boot, 100.0m);
        var published = withHeartbeat.ProcessSample(Boot.AddSeconds(1), 100.0m + deltaGrams);
        Assert.NotNull(published.Telemetry);
        Assert.Equal(expectStable, published.Telemetry!.Stable);
    }

    [Fact]
    public void Contract_telemetry_payload_is_snake_case_with_one_decimal_weight()
    {
        var payload = new TelemetryPayload(1_765_890_000_123, 312.4m, true, 1024);
        Assert.Equal(
            """{"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}""",
            payload.ToContractJson());
    }

    [Fact]
    public void Connect_status_matches_contract_fields()
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromMinutes(5));
        var at = Boot.AddSeconds(12);
        var status = emulator.CreateConnectStatus(at);
        Assert.Equal(
            $$"""{"online":true,"ts":{{at.ToUnixTimeMilliseconds()}},"fw":"0.1.0+sim","uptime_s":12,"rssi":-61,"cal_factor":-7050.0,"last_tare_ts":0,"time_synced":true}""",
            status.ToContractJson());
    }

    [Fact]
    public void After_tare_telemetry_and_status_include_last_tare_ts()
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromMinutes(5));
        emulator.ProcessSample(Boot, 300.0m);
        var tareAt = Boot.AddSeconds(4);
        emulator.ApplyTare(tareAt);

        var decision = emulator.ProcessSample(tareAt.AddSeconds(1), 0.2m);
        Assert.NotNull(decision.Telemetry);
        Assert.Equal(tareAt.ToUnixTimeMilliseconds(), decision.Telemetry!.LastTareTs);
        Assert.Contains("\"last_tare_ts\":", decision.Telemetry.ToContractJson(), StringComparison.Ordinal);

        var status = emulator.CreateConnectStatus(tareAt.AddSeconds(2));
        Assert.Equal(tareAt.ToUnixTimeMilliseconds(), status.LastTareTs);
    }

    [Fact]
    public void LastTareTs_is_zero_until_ApplyTare()
    {
        var emulator = new DeviceEmulator(Boot, TimeSpan.FromMinutes(5));
        Assert.Equal(0, emulator.LastTareTs);

        var tareAt = Boot.AddSeconds(4);
        emulator.ApplyTare(tareAt);

        Assert.Equal(tareAt.ToUnixTimeMilliseconds(), emulator.LastTareTs);
    }

    [Fact]
    public void Last_will_payload_is_online_false_only()
    {
        Assert.Equal("""{"online":false}""", StatusPayload.LastWill.ToContractJson());
    }

    [Fact]
    public void FakeTimeProvider_drives_timestamps_without_waiting()
    {
        var time = new FakeTimeProvider(Boot);
        var emulator = new DeviceEmulator(time.GetUtcNow(), TimeSpan.FromSeconds(5));
        Assert.NotNull(emulator.ProcessSample(time.GetUtcNow(), 50.0m).Telemetry);

        time.Advance(TimeSpan.FromSeconds(4));
        Assert.Null(emulator.ProcessSample(time.GetUtcNow(), 50.0m).Telemetry);

        time.Advance(TimeSpan.FromSeconds(1));
        var heartbeat = emulator.ProcessSample(time.GetUtcNow(), 50.0m);
        Assert.NotNull(heartbeat.Telemetry);
        Assert.Equal(time.GetUtcNow().ToUnixTimeMilliseconds(), heartbeat.Telemetry!.Ts);
    }
}
