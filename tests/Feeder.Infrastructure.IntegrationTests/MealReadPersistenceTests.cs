using Feeder.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class MealReadPersistenceTests : IAsyncLifetime
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset FromUtc = DateTimeOffset.Parse(
        "2026-12-25T03:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);
    private static readonly DateTimeOffset ToUtc = DateTimeOffset.Parse(
        "2026-12-26T03:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    private readonly SqlServerFixture _sql;

    public MealReadPersistenceTests(SqlServerFixture sql)
    {
        _sql = sql;
    }

    public async ValueTask InitializeAsync() =>
        await _sql.ResetTablesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ListAsync_returns_only_that_device_inside_the_half_open_range_in_order()
    {
        var first = new FeedingEvent.Meal(FromUtc.AddHours(2), FromUtc.AddHours(2).AddMinutes(8), 6.0m);
        var second = new FeedingEvent.Meal(FromUtc.AddHours(10), FromUtc.AddHours(10).AddMinutes(6), 12.0m);
        var before = new FeedingEvent.Meal(FromUtc.AddMinutes(-1), FromUtc.AddMinutes(4), 9.0m);
        var atEnd = new FeedingEvent.Meal(ToUtc, ToUtc.AddMinutes(5), 11.0m);
        var otherDevice = new FeedingEvent.Meal(FromUtc.AddHours(4), FromUtc.AddHours(4).AddMinutes(7), 15.0m);

        await using (var harness = new PersistenceHarness(_sql.CreateContext()))
        {
            harness.FeedingEvents.Add(DeviceId, second);
            harness.FeedingEvents.Add(DeviceId, before);
            harness.FeedingEvents.Add("feeder-02", otherDevice);
            harness.FeedingEvents.Add(DeviceId, first);
            harness.FeedingEvents.Add(DeviceId, atEnd);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var loaded = new PersistenceHarness(_sql.CreateContext());
        var meals = await loaded.MealReads.ListAsync(
            DeviceId,
            FromUtc,
            ToUtc,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, meals.Count);
        Assert.Equal(first.StartedAt, meals[0].StartedAt);
        Assert.Equal(first.EndedAt, meals[0].EndedAt);
        Assert.Equal(6.0m, meals[0].ConsumedGrams);
        Assert.Equal(second.StartedAt, meals[1].StartedAt);
        Assert.Equal(second.EndedAt, meals[1].EndedAt);
        Assert.Equal(12.0m, meals[1].ConsumedGrams);

        await using var db = _sql.CreateContext();
        Assert.Equal(5, await db.Meals.CountAsync(TestContext.Current.CancellationToken));
    }
}
