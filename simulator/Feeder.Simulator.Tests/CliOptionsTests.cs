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
            "--noise"
        ]);

        Assert.Equal("meal", options.Scenario);
        Assert.Equal("feeder-02", options.DeviceId);
        Assert.Equal("10.0.0.1", options.Host);
        Assert.Equal(1884, options.Port);
        Assert.Equal(60, options.Speed);
        Assert.Equal(5, options.HeartbeatSeconds);
        Assert.Equal(120, options.ClockOffsetSeconds);
        Assert.True(options.Noise);
    }

    [Fact]
    public void Parse_requires_scenario()
    {
        Assert.Throws<CliUsageException>(() => CliOptions.Parse(["--device", "feeder-01"]));
    }
}
