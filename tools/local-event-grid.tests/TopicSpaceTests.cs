using LocalEventGrid;

namespace LocalEventGrid.Tests;

public sealed class TopicSpaceTests
{
    [Fact]
    public void Client_may_publish_to_its_own_topic()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder-01",
            "feeder/feeder-01/telemetry",
            out var reason);

        Assert.True(allowed);
        Assert.Equal(string.Empty, reason);
    }

    [Fact]
    public void Client_cannot_publish_to_another_devices_topic()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder-01",
            "feeder/feeder-02/telemetry",
            out var reason);

        Assert.False(allowed);
        Assert.Contains("feeder-01", reason, StringComparison.Ordinal);
        Assert.Contains("feeder/feeder-02/telemetry", reason, StringComparison.Ordinal);
    }
}
