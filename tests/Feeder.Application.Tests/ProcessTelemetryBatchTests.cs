using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class ProcessTelemetryBatchTests
{
    private const string DeviceA = "feeder-01";
    private const string DeviceB = "feeder-02";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DetectionThresholds Thresholds = new();

    [Fact]
    public async Task Batch_with_two_devices_loads_and_saves_each_device_separately()
    {
        var harness = new Harness();

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 100.0m, sequence: 1),
            Incoming(DeviceB, T0, 200.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 100.0m, sequence: 2),
            Incoming(DeviceB, T0.AddSeconds(10), 200.0m, sequence: 2)
        ]);

        await harness.DetectorStates.Received(1).GetAsync(DeviceA, Arg.Any<CancellationToken>());
        await harness.DetectorStates.Received(1).GetAsync(DeviceB, Arg.Any<CancellationToken>());
        harness.DetectorStates.Received(1).Save(DeviceA, Arg.Any<DetectorSnapshot>(), T0.AddSeconds(10));
        harness.DetectorStates.Received(1).Save(DeviceB, Arg.Any<DetectorSnapshot>(), T0.AddSeconds(10));
        await harness.UnitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(4, harness.StoredReadings.Count);
        Assert.Empty(harness.StoredEvents);
    }

    [Fact]
    public async Task New_device_starts_empty_and_saves_state_after_the_batch()
    {
        var harness = new Harness();
        harness.DetectorStates.GetAsync(DeviceA, Arg.Any<CancellationToken>())
            .Returns((DetectorState?)null);

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 100.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 90.0m, sequence: 2)
        ]);

        Assert.Empty(harness.StoredEvents);
        var saved = Assert.Single(harness.SavedStates);
        Assert.Equal(DeviceA, saved.DeviceId);
        Assert.True(saved.State.Snapshot.MealOpen);
        Assert.Equal(T0, saved.State.Snapshot.MealStartedAt);
        Assert.Equal(T0.AddSeconds(10), saved.State.LastReadingAt);
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Tare_jump_with_last_tare_ts_does_not_store_a_meal()
    {
        var harness = new Harness();

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 300.0m, sequence: 1),
            new IncomingReading(
                new WeightReading(DeviceA, T0.AddSeconds(10), 0.2m, true, 2, T0.AddSeconds(9)),
                T0.AddSeconds(10)),
            Incoming(DeviceA, T0.AddSeconds(10 + Thresholds.WindowSeconds), 0.2m, sequence: 3)
        ]);

        Assert.Empty(harness.StoredEvents);
        var saved = Assert.Single(harness.SavedStates);
        Assert.False(saved.State.Snapshot.MealOpen);
        Assert.Equal(T0.AddSeconds(9), saved.State.Snapshot.LastTareAt);
    }

    [Fact]
    public async Task Readings_out_of_order_inside_the_batch_are_sorted_before_the_detector()
    {
        var harness = new Harness();

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0.AddSeconds(10 + Thresholds.WindowSeconds), 90.0m, sequence: 3),
            Incoming(DeviceA, T0, 100.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 90.0m, sequence: 2)
        ]);

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(harness.StoredEvents).FeedingEvent);
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(T0.AddSeconds(10 + Thresholds.WindowSeconds), meal.EndedAt);
        Assert.Equal(10.0m, meal.ConsumedGrams);
        Assert.Equal(
            [T0, T0.AddSeconds(10), T0.AddSeconds(10 + Thresholds.WindowSeconds)],
            harness.StoredReadings.Select(item => item.Reading.Timestamp).ToArray());
    }

    [Fact]
    public async Task Redelivered_batch_stores_nothing_and_does_not_change_state()
    {
        var harness = new Harness();
        var existingDetector = new MealDetector(DeviceA, Thresholds);
        existingDetector.Process(Stable(DeviceA, T0, 100.0m, sequence: 1));
        existingDetector.Process(Stable(DeviceA, T0.AddSeconds(10), 90.0m, sequence: 2));
        var existing = new DetectorState(existingDetector.ToSnapshot(), T0.AddSeconds(10));
        harness.DetectorStates.GetAsync(DeviceA, Arg.Any<CancellationToken>()).Returns(existing);

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 100.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 90.0m, sequence: 2)
        ]);

        Assert.Empty(harness.StoredReadings);
        Assert.Empty(harness.StoredEvents);
        harness.DetectorStates.DidNotReceive().Save(
            Arg.Any<string>(),
            Arg.Any<DetectorSnapshot>(),
            Arg.Any<DateTimeOffset?>());
        await harness.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Meal_across_two_batches_stores_one_meal()
    {
        var harness = new Harness();

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 200.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 180.0m, sequence: 2)
        ]);

        Assert.Empty(harness.StoredEvents);
        var afterFirst = Assert.Single(harness.SavedStates);
        Assert.True(afterFirst.State.Snapshot.MealOpen);

        harness.StoredEvents.Clear();
        harness.SavedStates.Clear();
        harness.DetectorStates.GetAsync(DeviceA, Arg.Any<CancellationToken>())
            .Returns(afterFirst.State);

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0.AddSeconds(10 + Thresholds.WindowSeconds), 180.0m, sequence: 3)
        ]);

        var stored = Assert.Single(harness.StoredEvents);
        Assert.Equal(DeviceA, stored.DeviceId);
        var meal = Assert.IsType<FeedingEvent.Meal>(stored.FeedingEvent);
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(T0.AddSeconds(10 + Thresholds.WindowSeconds), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
        var afterSecond = Assert.Single(harness.SavedStates);
        Assert.False(afterSecond.State.Snapshot.MealOpen);
    }

    [Fact]
    public async Task Custom_window_seconds_are_passed_through_to_the_detector()
    {
        var thresholds = new DetectionThresholds { WindowSeconds = 5 };
        var harness = new Harness(thresholds);

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 200.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 180.0m, sequence: 2),
            Incoming(DeviceA, T0.AddSeconds(15), 180.0m, sequence: 3)
        ]);

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(harness.StoredEvents).FeedingEvent);
        Assert.Equal(T0.AddSeconds(15), meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
        Assert.Equal(5, harness.Sut.Thresholds.WindowSeconds);
    }

    [Theory]
    [InlineData(61, true)]
    [InlineData(60, false)]
    public async Task Reading_in_the_future_is_clock_suspect_only_when_beyond_tolerance(
        int secondsInTheFuture,
        bool expectClockSuspect)
    {
        await AssertClockSkewAsync(
            timestamp: T0.AddSeconds(secondsInTheFuture),
            enqueuedAt: T0,
            expectClockSuspect);
    }

    [Theory]
    [InlineData(61, true)]
    [InlineData(60, false)]
    public async Task Reading_late_is_clock_suspect_only_when_beyond_tolerance(
        int secondsLate,
        bool expectClockSuspect)
    {
        await AssertClockSkewAsync(
            timestamp: T0,
            enqueuedAt: T0.AddSeconds(secondsLate),
            expectClockSuspect);
    }

    [Fact]
    public async Task Clock_suspect_reading_in_the_middle_of_a_meal_does_not_break_the_meal()
    {
        var harness = new Harness();
        var closeAt = T0.AddSeconds(10 + Thresholds.WindowSeconds);

        await harness.ExecuteAsync(
        [
            Incoming(DeviceA, T0, 200.0m, sequence: 1),
            Incoming(DeviceA, T0.AddSeconds(10), 180.0m, sequence: 2),
            new IncomingReading(
                Stable(DeviceA, T0.AddSeconds(20), 250.0m, sequence: 3),
                T0.AddSeconds(20 + 61)),
            Incoming(DeviceA, closeAt, 180.0m, sequence: 4)
        ]);

        var suspect = Assert.Single(harness.StoredReadings, item => item.IsClockSuspect);
        Assert.Equal(T0.AddSeconds(20), suspect.Reading.Timestamp);
        Assert.Equal(250.0m, suspect.Reading.WeightGrams);

        var meal = Assert.IsType<FeedingEvent.Meal>(Assert.Single(harness.StoredEvents).FeedingEvent);
        Assert.Equal(T0, meal.StartedAt);
        Assert.Equal(closeAt, meal.EndedAt);
        Assert.Equal(20.0m, meal.ConsumedGrams);
        Assert.DoesNotContain(harness.StoredEvents, item => item.FeedingEvent is FeedingEvent.Refill);

        var saved = Assert.Single(harness.SavedStates);
        Assert.Equal(closeAt, saved.State.LastReadingAt);
        Assert.False(saved.State.Snapshot.MealOpen);
    }

    private static async Task AssertClockSkewAsync(
        DateTimeOffset timestamp,
        DateTimeOffset enqueuedAt,
        bool expectClockSuspect)
    {
        var harness = new Harness();
        var existingDetector = new MealDetector(DeviceA, Thresholds);
        existingDetector.Process(Stable(DeviceA, T0.AddMinutes(-5), 100.0m, sequence: 1));
        var previousLastReadingAt = T0.AddMinutes(-5);
        harness.DetectorStates.GetAsync(DeviceA, Arg.Any<CancellationToken>())
            .Returns(new DetectorState(existingDetector.ToSnapshot(), previousLastReadingAt));

        await harness.ExecuteAsync(
        [
            new IncomingReading(Stable(DeviceA, timestamp, 100.0m, sequence: 2), enqueuedAt)
        ]);

        var stored = Assert.Single(harness.StoredReadings);
        Assert.Equal(expectClockSuspect, stored.IsClockSuspect);
        var saved = Assert.Single(harness.SavedStates);
        if (expectClockSuspect)
        {
            Assert.Equal(previousLastReadingAt, saved.State.LastReadingAt);
            Assert.Equal(previousLastReadingAt, saved.State.Snapshot.LastProcessedAt);
        }
        else
        {
            Assert.Equal(timestamp, saved.State.LastReadingAt);
            Assert.Equal(timestamp, saved.State.Snapshot.LastProcessedAt);
        }
    }

    private static IncomingReading Incoming(
        string deviceId,
        DateTimeOffset timestamp,
        decimal weightGrams,
        int sequence) =>
        new(Stable(deviceId, timestamp, weightGrams, sequence), timestamp);

    private static WeightReading Stable(
        string deviceId,
        DateTimeOffset timestamp,
        decimal weightGrams,
        int sequence) =>
        new(deviceId, timestamp, weightGrams, true, sequence);

    private sealed class Harness
    {
        public Harness(DetectionThresholds? thresholds = null)
        {
            DetectorStates.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((DetectorState?)null);
            DetectorStates
                .When(repository => repository.Save(
                    Arg.Any<string>(),
                    Arg.Any<DetectorSnapshot>(),
                    Arg.Any<DateTimeOffset?>()))
                .Do(call => SavedStates.Add((
                    call.ArgAt<string>(0),
                    new DetectorState(call.ArgAt<DetectorSnapshot>(1), call.ArgAt<DateTimeOffset?>(2)))));
            Readings
                .When(repository => repository.Add(
                    Arg.Any<WeightReading>(),
                    Arg.Any<DateTimeOffset>(),
                    Arg.Any<bool>()))
                .Do(call => StoredReadings.Add((
                    call.ArgAt<WeightReading>(0),
                    call.ArgAt<DateTimeOffset>(1),
                    call.ArgAt<bool>(2))));
            FeedingEvents
                .When(repository => repository.Add(Arg.Any<string>(), Arg.Any<FeedingEvent>()))
                .Do(call => StoredEvents.Add((call.ArgAt<string>(0), call.ArgAt<FeedingEvent>(1))));

            Sut = new ProcessTelemetryBatch(
                DetectorStates,
                Readings,
                FeedingEvents,
                UnitOfWork,
                thresholds);
        }

        public IDetectorStateRepository DetectorStates { get; } = Substitute.For<IDetectorStateRepository>();

        public IReadingRepository Readings { get; } = Substitute.For<IReadingRepository>();

        public IFeedingEventRepository FeedingEvents { get; } = Substitute.For<IFeedingEventRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public ProcessTelemetryBatch Sut { get; }

        public Task ExecuteAsync(IReadOnlyList<IncomingReading> batch) =>
            Sut.ExecuteAsync(batch, TestContext.Current.CancellationToken);

        public List<(string DeviceId, DetectorState State)> SavedStates { get; } = [];

        public List<(WeightReading Reading, DateTimeOffset EnqueuedAt, bool IsClockSuspect)> StoredReadings { get; } = [];

        public List<(string DeviceId, FeedingEvent FeedingEvent)> StoredEvents { get; } = [];
    }
}
