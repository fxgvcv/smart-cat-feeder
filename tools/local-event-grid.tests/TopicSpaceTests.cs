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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_client_id_is_rejected(string? clientId)
    {
        var allowed = TopicSpace.TryAuthorizePublish(clientId, "feeder/feeder-01/telemetry", out var reason);

        Assert.False(allowed);
        Assert.Contains("Client id is empty", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Client_id_with_slash_is_rejected()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder/01",
            "feeder/feeder/01/telemetry",
            out var reason);

        Assert.False(allowed);
        Assert.Contains("contains '/'", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_topic_is_rejected()
    {
        var allowed = TopicSpace.TryAuthorizePublish("feeder-01", string.Empty, out var reason);

        Assert.False(allowed);
        Assert.Contains("rejected topic", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Commands_client_may_publish_tare_command()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder-commands",
            "feeder/feeder-01/cmd/tare",
            out var reason);

        Assert.True(allowed);
        Assert.Equal(string.Empty, reason);
    }

    [Fact]
    public void Commands_client_cannot_publish_tare_result()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder-commands",
            "feeder/feeder-01/cmd/tare/result",
            out var reason);

        Assert.False(allowed);
        Assert.Contains("feeder-commands", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Commands_client_empty_topic_is_rejected()
    {
        var allowed = TopicSpace.TryAuthorizePublish("feeder-commands", string.Empty, out var reason);

        Assert.False(allowed);
        Assert.Contains("feeder-commands", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Device_cannot_publish_cmd_tare()
    {
        var allowed = TopicSpace.TryAuthorizePublish(
            "feeder-01",
            "feeder/feeder-01/cmd/tare",
            out var reason);

        Assert.False(allowed);
        Assert.Contains("rejected topic", reason, StringComparison.Ordinal);
    }
}
