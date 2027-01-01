using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.Events;
using Feeder.Domain.Services;
using Feeder.Infrastructure;
using Feeder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Infrastructure.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class SqlPersistenceTests : IAsyncLifetime
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);
    private static readonly DetectionThresholds Thresholds = new();

    private readonly SqlServerFixture _sql;

    public SqlPersistenceTests(SqlServerFixture sql)
    {
        _sql = sql;
    }

    public async ValueTask InitializeAsync() =>
        await _sql.ResetTablesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Reading_round_trip_preserves_decimal_and_datetimeoffset()
    {
        var timestamp = new DateTimeOffset(2026, 3, 15, 10, 30, 45, 123, TimeSpan.FromHours(-3));
        var enqueuedAt = timestamp.AddSeconds(2);
        var reading = new WeightReading(DeviceId, timestamp, 123.4m, true, 7);

        await using (var harness = CreateHarness())
        {
            harness.Readings.Add(reading, enqueuedAt, isClockSuspect: true);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var db = _sql.CreateContext();
        var row = Assert.Single(await db.Readings.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(DeviceId, row.DeviceId);
        Assert.Equal(timestamp, row.Timestamp);
        Assert.Equal(timestamp.Offset, row.Timestamp.Offset);
        Assert.Equal(123.4m, row.WeightGrams);
        Assert.True(row.IsStable);
        Assert.Equal(7, row.Sequence);
        Assert.Equal(enqueuedAt, row.EnqueuedAt);
        Assert.Equal(enqueuedAt.Offset, row.EnqueuedAt.Offset);
        Assert.True(row.IsClockSuspect);
    }

    [Fact]
    public async Task SaveChanges_through_UnitOfWork_succeeds_when_retry_on_failure_is_enabled()
    {
        var reading = new WeightReading(DeviceId, T0, 100.0m, true, 1);
        var options = new DbContextOptionsBuilder<FeederDbContext>()
            .UseSqlServer(_sql.ConnectionString, sql => sql.EnableRetryOnFailure())
            .Options;

        await using (var db = new FeederDbContext(options))
        {
            var readings = new ReadingRepository(db);
            var unitOfWork = new UnitOfWork(db, readings);
            readings.Add(reading, T0, isClockSuspect: false);
            await unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verify = _sql.CreateContext();
        var row = Assert.Single(await verify.Readings.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(DeviceId, row.DeviceId);
        Assert.Equal(T0, row.Timestamp);
        Assert.Equal(100.0m, row.WeightGrams);
        Assert.Equal(1, row.Sequence);
    }

    [Fact]
    public async Task SaveChanges_retries_after_the_first_save_throws_and_stores_both_readings()
    {
        var first = new WeightReading(DeviceId, T0, 100.0m, true, 1);
        var second = new WeightReading(DeviceId, T0.AddSeconds(1), 101.0m, true, 2);
        var interceptor = new ThrowOnFirstSaveInterceptor();
        var options = new DbContextOptionsBuilder<FeederDbContext>()
            .UseSqlServer(
                _sql.ConnectionString,
                sql => sql.ExecutionStrategy(dependencies => new RetryAnyExceptionStrategy(dependencies)))
            .AddInterceptors(interceptor)
            .Options;

        await using (var db = new FeederDbContext(options))
        {
            var readings = new ReadingRepository(db);
            var unitOfWork = new UnitOfWork(db, readings);
            readings.Add(first, T0, isClockSuspect: false);
            readings.Add(second, T0.AddSeconds(1), isClockSuspect: false);
            await unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verify = _sql.CreateContext();
        var rows = await verify.Readings
            .OrderBy(row => row.Sequence)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].Sequence);
        Assert.Equal(100.0m, rows[0].WeightGrams);
        Assert.Equal(T0, rows[0].Timestamp);
        Assert.Equal(2, rows[1].Sequence);
        Assert.Equal(101.0m, rows[1].WeightGrams);
        Assert.Equal(T0.AddSeconds(1), rows[1].Timestamp);
        Assert.Equal(2, interceptor.SaveAttempts);
    }

    [Fact]
    public async Task Same_reading_added_in_two_saves_stores_one_row()
    {
        var reading = new WeightReading(DeviceId, T0, 100.0m, true, 1);

        await using (var first = CreateHarness())
        {
            first.Readings.Add(reading, T0, isClockSuspect: false);
            await first.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var second = CreateHarness())
        {
            second.Readings.Add(reading, T0, isClockSuspect: false);
            await second.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var db = _sql.CreateContext();
        Assert.Equal(1, await db.Readings.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Same_reading_added_twice_in_one_save_stores_one_row()
    {
        var reading = new WeightReading(DeviceId, T0, 100.0m, true, 1);

        await using var harness = CreateHarness();
        harness.Readings.Add(reading, T0, isClockSuspect: false);
        harness.Readings.Add(reading, T0, isClockSuspect: false);
        await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, await harness.Db.Readings.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Detector_state_round_trip_preserves_mid_meal_snapshot()
    {
        var detector = new MealDetector(DeviceId, Thresholds);
        detector.Process(new WeightReading(DeviceId, T0, 200.0m, true, 1));
        detector.Process(new WeightReading(DeviceId, T0.AddSeconds(10), 180.0m, true, 2));
        var snapshot = detector.ToSnapshot();
        Assert.True(snapshot.MealOpen);
        var lastReadingAt = T0.AddSeconds(10);

        await using (var harness = CreateHarness())
        {
            harness.DetectorStates.Save(DeviceId, snapshot, lastReadingAt);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var loadedHarness = CreateHarness();
        var loaded = await loadedHarness.DetectorStates.GetAsync(
            DeviceId,
            TestContext.Current.CancellationToken);
        Assert.NotNull(loaded);
        AssertSnapshotsEqual(snapshot, loaded.Snapshot);
        Assert.Equal(lastReadingAt, loaded.LastReadingAt);
    }

    [Fact]
    public async Task Detector_state_round_trip_supports_null_LastReadingAt()
    {
        var snapshot = new MealDetector(DeviceId, Thresholds).ToSnapshot();

        await using (var harness = CreateHarness())
        {
            harness.DetectorStates.Save(DeviceId, snapshot, lastReadingAt: null);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var loadedHarness = CreateHarness();
        var loaded = await loadedHarness.DetectorStates.GetAsync(
            DeviceId,
            TestContext.Current.CancellationToken);
        Assert.NotNull(loaded);
        Assert.Null(loaded.LastReadingAt);
        AssertSnapshotsEqual(snapshot, loaded.Snapshot);
    }

    [Fact]
    public async Task Concurrent_detector_state_saves_throw_on_the_second_commit()
    {
        var initial = new MealDetector(DeviceId, Thresholds).ToSnapshot();

        await using (var seed = CreateHarness())
        {
            seed.DetectorStates.Save(DeviceId, initial, T0);
            await seed.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var first = CreateHarness();
        await using var second = CreateHarness();

        var firstState = await first.DetectorStates.GetAsync(DeviceId, TestContext.Current.CancellationToken);
        var secondState = await second.DetectorStates.GetAsync(DeviceId, TestContext.Current.CancellationToken);
        Assert.NotNull(firstState);
        Assert.NotNull(secondState);

        first.DetectorStates.Save(DeviceId, firstState.Snapshot, T0.AddSeconds(1));
        second.DetectorStates.Save(DeviceId, secondState.Snapshot, T0.AddSeconds(2));

        await first.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => second.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Meal_and_refill_are_persisted_in_their_tables()
    {
        var meal = new FeedingEvent.Meal(T0, T0.AddMinutes(5), 20.0m);
        var refill = new FeedingEvent.Refill(T0.AddMinutes(6), 40.0m);

        await using (var harness = CreateHarness())
        {
            harness.FeedingEvents.Add(DeviceId, meal);
            harness.FeedingEvents.Add(DeviceId, refill);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var db = _sql.CreateContext();
        var mealRow = Assert.Single(await db.Meals.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(DeviceId, mealRow.DeviceId);
        Assert.Equal(T0, mealRow.StartedAt);
        Assert.Equal(T0.AddMinutes(5), mealRow.EndedAt);
        Assert.Equal(20.0m, mealRow.ConsumedGrams);

        var refillRow = Assert.Single(await db.Refills.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(DeviceId, refillRow.DeviceId);
        Assert.Equal(T0.AddMinutes(6), refillRow.At);
        Assert.Equal(40.0m, refillRow.AddedGrams);
    }

    [Fact]
    public async Task ProcessTelemetryBatch_opens_and_closes_one_meal_and_ignores_redelivery()
    {
        var firstBatch = new IncomingReading[]
        {
            Incoming(T0, 200.0m, sequence: 1),
            Incoming(T0.AddSeconds(10), 180.0m, sequence: 2)
        };
        var secondBatch = new IncomingReading[]
        {
            Incoming(T0.AddSeconds(10 + Thresholds.WindowSeconds), 180.0m, sequence: 3)
        };

        await ExecuteBatchAsync(firstBatch);
        await ExecuteBatchAsync(secondBatch);

        await using (var db = _sql.CreateContext())
        {
            Assert.Equal(1, await db.Meals.CountAsync(TestContext.Current.CancellationToken));
            var meal = Assert.Single(await db.Meals.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Equal(T0, meal.StartedAt);
            Assert.Equal(T0.AddSeconds(10 + Thresholds.WindowSeconds), meal.EndedAt);
            Assert.Equal(20.0m, meal.ConsumedGrams);
            Assert.Equal(3, await db.Readings.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await db.Refills.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(1, await db.DetectorStates.CountAsync(TestContext.Current.CancellationToken));
        }

        await ExecuteBatchAsync(firstBatch);
        await ExecuteBatchAsync(secondBatch);

        await using (var db = _sql.CreateContext())
        {
            Assert.Equal(1, await db.Meals.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(3, await db.Readings.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await db.Refills.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(1, await db.DetectorStates.CountAsync(TestContext.Current.CancellationToken));
        }
    }

    private PersistenceHarness CreateHarness() => new(_sql.CreateContext());

    private async Task ExecuteBatchAsync(IReadOnlyList<IncomingReading> batch)
    {
        var services = new ServiceCollection();
        services.AddFeederInfrastructure(_sql.ConnectionString);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var process = new ProcessTelemetryBatch(
            scope.ServiceProvider.GetRequiredService<IDetectorStateRepository>(),
            scope.ServiceProvider.GetRequiredService<IReadingRepository>(),
            scope.ServiceProvider.GetRequiredService<IFeedingEventRepository>(),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        await process.ExecuteAsync(batch, TestContext.Current.CancellationToken);
    }

    private static IncomingReading Incoming(DateTimeOffset timestamp, decimal weightGrams, int sequence) =>
        new(new WeightReading(DeviceId, timestamp, weightGrams, true, sequence), timestamp);

    private static void AssertSnapshotsEqual(DetectorSnapshot expected, DetectorSnapshot actual)
    {
        Assert.Equal(expected.MealOpen, actual.MealOpen);
        Assert.Equal(expected.MealStartedAt, actual.MealStartedAt);
        Assert.Equal(expected.MealStartGrams, actual.MealStartGrams);
        Assert.Equal(expected.MealLowestGrams, actual.MealLowestGrams);
        Assert.Equal(expected.LastDropAt, actual.LastDropAt);
        Assert.Equal(expected.LastProcessedAt, actual.LastProcessedAt);
        Assert.Equal(expected.Window.Count, actual.Window.Count);
        for (var i = 0; i < expected.Window.Count; i++)
        {
            Assert.Equal(expected.Window[i].Timestamp, actual.Window[i].Timestamp);
            Assert.Equal(expected.Window[i].Timestamp.Offset, actual.Window[i].Timestamp.Offset);
            Assert.Equal(expected.Window[i].WeightGrams, actual.Window[i].WeightGrams);
        }
    }

    /// <summary>
    /// Test-only strategy: retry any exception, two attempts (one retry).
    /// </summary>
    private sealed class RetryAnyExceptionStrategy : ExecutionStrategy
    {
        public RetryAnyExceptionStrategy(ExecutionStrategyDependencies dependencies)
            : base(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
        {
        }

        protected override bool ShouldRetryOn(Exception exception) => true;
    }

    private sealed class ThrowOnFirstSaveInterceptor : SaveChangesInterceptor
    {
        private int _saveAttempts;

        public int SaveAttempts => _saveAttempts;

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            ThrowOnFirstSave();
            return result;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ThrowOnFirstSave();
            return ValueTask.FromResult(result);
        }

        private void ThrowOnFirstSave()
        {
            if (Interlocked.Increment(ref _saveAttempts) == 1)
            {
                throw new InvalidOperationException("Simulated failure on the first save.");
            }
        }
    }
}
