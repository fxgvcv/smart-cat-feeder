using LocalEventGrid;

namespace LocalEventGrid.Tests;

public sealed class MqttRouteFilterTests
{
    [Theory]
    [InlineData("feeder/feeder-01/telemetry")]
    [InlineData("feeder/feeder-01/status")]
    [InlineData("feeder/feeder-01/cmd/tare/result")]
    public void Routed_uplink_topics_are_forwarded(string topic)
    {
        Assert.True(MqttRouteFilter.ShouldForward(topic));
    }

    [Theory]
    [InlineData("feeder/feeder-01/cmd/tare")]
    [InlineData("feeder/feeder-01/other")]
    [InlineData("other/feeder-01/telemetry")]
    [InlineData(null)]
    [InlineData("")]
    public void Other_topics_are_not_forwarded(string? topic)
    {
        Assert.False(MqttRouteFilter.ShouldForward(topic));
    }
}
