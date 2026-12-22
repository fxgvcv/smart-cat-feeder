namespace Feeder.Simulator.Tests;

public sealed class CliOptionsTests
{
    [Fact]
    public void Parse_reads_all_flags()
    {
        var options = CliOptions.Parse(
        [
            "--scenario", "meal",
            "--device", "feeder-02",
            "--host", "10.0.0.1",
            "--port", "1884",
            "--speed", "60",
            "--heartbeat-seconds", "5",
            "--clock-offset-seconds", "120",
            "--noise",
            "--crash-after-seconds", "15"
        ]);

        Assert.Equal("meal", options.Scenario);
        Assert.Equal("feeder-02", options.DeviceId);
        Assert.Equal("10.0.0.1", options.Host);
        Assert.Equal(1884, options.Port);
        Assert.Equal(60, options.Speed);
        Assert.Equal(5, options.HeartbeatSeconds);
        Assert.Equal(120, options.ClockOffsetSeconds);
        Assert.True(options.Noise);
        Assert.Equal(15, options.CrashAfterSeconds);
        Assert.Null(options.FreezeAfterSeconds);
    }

    [Fact]
    public void Parse_reads_freeze_after_seconds()
    {
        var options = CliOptions.Parse(
        [
            "--scenario", "idle",
            "--freeze-after-seconds", "15"
        ]);

        Assert.Equal(15, options.FreezeAfterSeconds);
        Assert.Null(options.CrashAfterSeconds);
    }

    [Fact]
    public void Parse_rejects_crash_and_freeze_together()
    {
        Assert.Throws<CliUsageException>(() => CliOptions.Parse(
        [
            "--scenario", "idle",
            "--crash-after-seconds", "10",
            "--freeze-after-seconds", "10"
        ]));
    }

    [Fact]
    public void Parse_requires_scenario()
    {
        Assert.Throws<CliUsageException>(() => CliOptions.Parse(["--device", "feeder-01"]));
    }
}
