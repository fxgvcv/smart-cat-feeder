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
}
