using Azure.Messaging.EventHubs;
using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;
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
        var tare = Event(
            sequenceNumber: 12,
            CloudEventFixtures.NonTelemetry("feeder/feeder-01/cmd/tare/result"));
        var validBase64 = Event(
            sequenceNumber: 13,
            CloudEventFixtures.TelemetryWithDataBase64());

        await harness.Processor.ProcessAsync(
            [valid, invalid, tare, validBase64],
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
        Assert.Empty(harness.StoredStatuses);
    }

    [Fact]
    public async Task Mixed_batch_with_telemetry_status_and_Last_Will_hits_both_use_cases()
    {
        var harness = new Harness();
        var telemetry = Event(sequenceNumber: 1, CloudEventFixtures.TelemetryWithData());
        var status = Event(sequenceNumber: 2, CloudEventFixtures.StatusWithData());
        var lastWill = Event(
            sequenceNumber: 3,
            CloudEventFixtures.StatusWithData(CloudEventFixtures.LastWillPayloadJson));

        await harness.Processor.ProcessAsync(
            [telemetry, status, lastWill],
            TestContext.Current.CancellationToken);

        Assert.Single(harness.StoredReadings);
        Assert.Equal(2, harness.StoredStatuses.Count);
        Assert.Contains(harness.StoredStatuses, s => !s.IsLastWill && s.Firmware == "0.1.0");
        Assert.Contains(harness.StoredStatuses, s => s.IsLastWill && s.Firmware is null);
        // One SaveChanges for telemetry device + one per status stored.
        await harness.UnitOfWork.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Valid_tare_result_marks_the_pending_request_succeeded()
    {
        var harness = new Harness();
        const string requestId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        var pending = new TareRequest(requestId, "feeder-01", CloudEventFixtures.EnqueuedAt);
        harness.TareRequests.GetAsync(requestId, Arg.Any<CancellationToken>()).Returns(pending);
        var payload = """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":1765890005000}""";

        await harness.Processor.ProcessAsync(
            [Event(sequenceNumber: 20, CloudEventFixtures.TelemetryWithData(payload, "feeder/feeder-01/cmd/tare/result"))],
            TestContext.Current.CancellationToken);

        Assert.Equal(TareRequestStatus.Succeeded, pending.Status);
        harness.TareRequests.Received(1).Update(pending);
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_tare_result_is_ignored_without_failing_the_batch()
    {
        var harness = new Harness();
        var payload = """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":1765890005000}""";

        await harness.Processor.ProcessAsync(
            [Event(sequenceNumber: 21, CloudEventFixtures.TelemetryWithData(payload, "feeder/feeder-01/cmd/tare/result"))],
            TestContext.Current.CancellationToken);

        harness.TareRequests.DidNotReceive().Update(Arg.Any<TareRequest>());
        await harness.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Empty(harness.StoredReadings);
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
            DeviceStatuses.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((DeviceStatus?)null);
            TareRequests.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((TareRequest?)null);
            Readings
                .When(repository => repository.Add(
                    Arg.Any<WeightReading>(),
                    Arg.Any<DateTimeOffset>(),
                    Arg.Any<bool>()))
                .Do(call => StoredReadings.Add((
                    call.ArgAt<WeightReading>(0),
                    call.ArgAt<DateTimeOffset>(1),
                    call.ArgAt<bool>(2))));
            DeviceStatuses
                .When(repository => repository.Upsert(Arg.Any<DeviceStatus>()))
                .Do(call => StoredStatuses.Add(call.ArgAt<DeviceStatus>(0)));

            Processor = new TelemetryBatchProcessor(
                new ProcessTelemetryBatch(DetectorStates, Readings, FeedingEvents, UnitOfWork),
                new RecordDeviceStatus(DeviceStatuses, UnitOfWork),
                new HandleTareResult(TareRequests, UnitOfWork),
                new EnabledLogger<TelemetryBatchProcessor>());
        }

        public IDetectorStateRepository DetectorStates { get; } = Substitute.For<IDetectorStateRepository>();

        public IReadingRepository Readings { get; } = Substitute.For<IReadingRepository>();

        public IFeedingEventRepository FeedingEvents { get; } = Substitute.For<IFeedingEventRepository>();

        public IDeviceStatusRepository DeviceStatuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public ITareRequestRepository TareRequests { get; } = Substitute.For<ITareRequestRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public TelemetryBatchProcessor Processor { get; }

        public List<(WeightReading Reading, DateTimeOffset EnqueuedAt, bool IsClockSuspect)> StoredReadings { get; } = [];

        public List<DeviceStatus> StoredStatuses { get; } = [];
    }
}
