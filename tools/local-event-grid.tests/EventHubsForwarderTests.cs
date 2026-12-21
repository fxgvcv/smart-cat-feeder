using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using LocalEventGrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LocalEventGrid.Tests;

public sealed class EventHubsForwarderTests
{
    [Fact]
    public void Missing_connection_string_throws()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new EventHubsForwarder(configuration, NullLogger<EventHubsForwarder>.Instance));

        Assert.Contains("EVENTHUB_CONNECTION_STRING", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Configuration_constructor_accepts_emulator_connection_string()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventHubs:ConnectionString"] =
                    "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",
                ["EventHubs:EventHubName"] = "feeder-telemetry"
            })
            .Build();

        await using var forwarder = new EventHubsForwarder(configuration, NullLogger<EventHubsForwarder>.Instance);
        Assert.NotNull(forwarder);
    }

    [Fact]
    public async Task Successful_send_uses_subject_as_partition_key()
    {
        var sender = new FakeEventHubSend();
        await using var forwarder = new EventHubsForwarder(
            sender,
            NullLogger<EventHubsForwarder>.Instance,
            _ => TimeSpan.Zero);

        await forwarder.SendAsync("""{"specversion":"1.0"}""", "feeder/feeder-01/telemetry", TestContext.Current.CancellationToken);

        Assert.Equal(1, sender.SendCount);
        Assert.Equal("feeder/feeder-01/telemetry", sender.LastPartitionKey);
        Assert.Equal("application/cloudevents+json", sender.LastContentType);
    }

    [Fact]
    public async Task Failed_send_is_retried_until_success()
    {
        var sender = new FakeEventHubSend { FailuresBeforeSuccess = 2 };
        await using var forwarder = new EventHubsForwarder(
            sender,
            NullLogger<EventHubsForwarder>.Instance,
            _ => TimeSpan.Zero);

        await forwarder.SendAsync("""{"specversion":"1.0"}""", "feeder/feeder-01/status", TestContext.Current.CancellationToken);

        Assert.Equal(3, sender.SendCount);
    }

    [Fact]
    public async Task Empty_arguments_are_rejected()
    {
        var sender = new FakeEventHubSend();
        await using var forwarder = new EventHubsForwarder(
            sender,
            NullLogger<EventHubsForwarder>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            forwarder.SendAsync(string.Empty, "feeder/feeder-01/telemetry", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            forwarder.SendAsync("{}", string.Empty, TestContext.Current.CancellationToken));
    }

    private sealed class FakeEventHubSend : IEventHubSend
    {
        public int FailuresBeforeSuccess { get; init; }

        public int SendCount { get; private set; }

        public string? LastPartitionKey { get; private set; }

        public string? LastContentType { get; private set; }

        public Task SendAsync(
            IReadOnlyList<EventData> events,
            SendEventOptions options,
            CancellationToken cancellationToken)
        {
            SendCount++;
            LastPartitionKey = options.PartitionKey;
            LastContentType = events[0].ContentType;
            if (SendCount <= FailuresBeforeSuccess)
            {
                throw new InvalidOperationException("send failed");
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
