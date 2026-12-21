using Azure.Messaging.EventHubs;
using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class TelemetryBatchProcessorTests
{
    [Fact]
    public async Task Mixed_batch_sends_only_valid_readings_to_the_use_case()
    {
        var harness = new Harness();
        var valid = Event(
            sequenceNumber: 10,
            CloudEventFixtures.TelemetryWithData());
        var invalid = Event(
            sequenceNumber: 11,
            CloudEventFixtures.TelemetryWithData("""{"ts":1765890000123,"stable":true,"seq":1024}"""));
        var status = Event(
            sequenceNumber: 12,
            CloudEventFixtures.NonTelemetry("feeder/feeder-01/status"));
        var validBase64 = Event(
            sequenceNumber: 13,
            CloudEventFixtures.TelemetryWithDataBase64());

        await harness.Processor.ProcessAsync(
            [valid, invalid, status, validBase64],
            TestContext.Current.CancellationToken);

        Assert.Equal(2, harness.StoredReadings.Count);
        Assert.All(
            harness.StoredReadings,
            stored =>
            {
                Assert.Equal(CloudEventFixtures.DeviceId, stored.Reading.DeviceId);
                Assert.Equal(CloudEventFixtures.EnqueuedAt, stored.EnqueuedAt);
            });
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Use_case_exceptions_propagate_so_the_batch_can_retry()
    {
        var harness = new Harness();
        harness.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("SQL is unavailable."));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Processor.ProcessAsync(
                [Event(sequenceNumber: 1, CloudEventFixtures.TelemetryWithData())],
                TestContext.Current.CancellationToken));

        Assert.Equal("SQL is unavailable.", exception.Message);
    }

    private static EventData Event(long sequenceNumber, string body) =>
        EventHubsModelFactory.EventData(
            eventBody: BinaryData.FromString(body),
            partitionKey: "feeder/feeder-01/telemetry",
            sequenceNumber: sequenceNumber,
            offsetString: sequenceNumber.ToString(),
            enqueuedTime: CloudEventFixtures.EnqueuedAt);

    private sealed class Harness
    {
        public Harness()
        {
            DetectorStates.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((DetectorState?)null);
            Readings
                .When(repository => repository.Add(
                    Arg.Any<WeightReading>(),
                    Arg.Any<DateTimeOffset>(),
                    Arg.Any<bool>()))
                .Do(call => StoredReadings.Add((
                    call.ArgAt<WeightReading>(0),
                    call.ArgAt<DateTimeOffset>(1),
                    call.ArgAt<bool>(2))));

            Processor = new TelemetryBatchProcessor(
                new TelemetryEventMapper(),
                new ProcessTelemetryBatch(DetectorStates, Readings, FeedingEvents, UnitOfWork),
                NullLogger<TelemetryBatchProcessor>.Instance);
        }

        public IDetectorStateRepository DetectorStates { get; } = Substitute.For<IDetectorStateRepository>();

        public IReadingRepository Readings { get; } = Substitute.For<IReadingRepository>();

        public IFeedingEventRepository FeedingEvents { get; } = Substitute.For<IFeedingEventRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public TelemetryBatchProcessor Processor { get; }

        public List<(WeightReading Reading, DateTimeOffset EnqueuedAt, bool IsClockSuspect)> StoredReadings { get; } = [];
    }
}
