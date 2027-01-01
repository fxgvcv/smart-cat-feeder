using Feeder.Domain.Entities;
using Feeder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class TareRequestPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);

    private readonly SqlServerFixture _sql;

    public TareRequestPersistenceTests(SqlServerFixture sql)
    {
        _sql = sql;
    }

    public async ValueTask InitializeAsync() =>
        await _sql.ResetTablesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Pending_request_round_trips_and_can_succeed()
    {
        const string requestId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        var request = new TareRequest(requestId, "feeder-01", T0);

        await using (var db = _sql.CreateContext())
        {
            var repository = new TareRequestRepository(db);
            var unitOfWork = new UnitOfWork(db, new ReadingRepository(db));
            repository.Add(request);
            await unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = _sql.CreateContext())
        {
            var repository = new TareRequestRepository(db);
            var loaded = await repository.GetAsync(requestId, TestContext.Current.CancellationToken);
            Assert.NotNull(loaded);
            Assert.Equal(TareRequestStatus.Pending, loaded.Status);
            loaded.CompleteSucceeded(T0.AddSeconds(3));
            repository.Update(loaded);
            await new UnitOfWork(db, new ReadingRepository(db))
                .SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verify = _sql.CreateContext();
        var row = Assert.Single(await verify.TareRequests.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(requestId, row.RequestId);
        Assert.Equal("feeder-01", row.DeviceId);
        Assert.Equal("Succeeded", row.Status);
        Assert.Equal(T0.AddSeconds(3), row.CompletedAt);
        Assert.Null(row.ErrorCode);
    }

    [Fact]
    public async Task Get_returns_null_when_the_request_is_missing()
    {
        await using var db = _sql.CreateContext();
        var loaded = await new TareRequestRepository(db)
            .GetAsync("missing-request-id", TestContext.Current.CancellationToken);
        Assert.Null(loaded);
    }

    [Fact]
    public async Task Update_loads_an_untracked_row_by_request_id()
    {
        const string requestId = "bbbbbbbb-cccc-dddd-eeee-ffffffffffff";
        var request = new TareRequest(requestId, "feeder-01", T0);

        await using (var db = _sql.CreateContext())
        {
            new TareRequestRepository(db).Add(request);
            await new UnitOfWork(db, new ReadingRepository(db))
                .SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = _sql.CreateContext())
        {
            var completed = new TareRequest(requestId, "feeder-01", T0);
            completed.CompleteFailed(T0.AddSeconds(2), "HX711_NOT_READY");
            db.ChangeTracker.Clear();
            new TareRequestRepository(db).Update(completed);
            await new UnitOfWork(db, new ReadingRepository(db))
                .SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verify = _sql.CreateContext();
        var row = Assert.Single(await verify.TareRequests.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Failed", row.Status);
        Assert.Equal("HX711_NOT_READY", row.ErrorCode);
        Assert.Equal(T0.AddSeconds(2), row.CompletedAt);
    }

    [Fact]
    public async Task Get_on_the_same_context_sees_Succeeded_after_another_context_completes()
    {
        const string requestId = "cccccccc-dddd-eeee-ffff-000000000000";
        var request = new TareRequest(requestId, "feeder-01", T0);

        await using (var seed = _sql.CreateContext())
        {
            new TareRequestRepository(seed).Add(request);
            await new UnitOfWork(seed, new ReadingRepository(seed))
                .SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var first = _sql.CreateContext();
        var firstRepository = new TareRequestRepository(first);
        var pending = await firstRepository.GetAsync(requestId, TestContext.Current.CancellationToken);
        Assert.NotNull(pending);
        Assert.Equal(TareRequestStatus.Pending, pending.Status);

        await using (var second = _sql.CreateContext())
        {
            var secondRepository = new TareRequestRepository(second);
            var loaded = await secondRepository.GetAsync(requestId, TestContext.Current.CancellationToken);
            Assert.NotNull(loaded);
            loaded.CompleteSucceeded(T0.AddSeconds(3));
            secondRepository.Update(loaded);
            await new UnitOfWork(second, new ReadingRepository(second))
                .SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var again = await firstRepository.GetAsync(requestId, TestContext.Current.CancellationToken);
        Assert.NotNull(again);
        Assert.Equal(TareRequestStatus.Succeeded, again.Status);
    }
}
