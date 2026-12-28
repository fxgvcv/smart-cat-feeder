using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class GetMealsTests
{
    private const string DeviceId = "feeder-01";
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly DateTimeOffset NowUtc = DateTimeOffset.Parse(
        "2026-12-25T15:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Meal_at_2358_local_counts_on_that_day()
    {
        var harness = new Harness();
        var started = Local(2026, 12, 25, 23, 58);
        var ended = Local(2026, 12, 26, 0, 3);
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([new StoredMeal(started, ended, 12.0m)]);

        var result = await harness.ExecuteAsync(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));

        Assert.Equal(1, result.MealCount);
        Assert.Equal(12.0m, result.TotalGrams);
        var day = Assert.Single(result.Days);
        Assert.Equal(new DateOnly(2026, 12, 25), day.Date);
        Assert.Equal(1, day.MealCount);
        Assert.Equal(12.0m, day.TotalGrams);
        var meal = Assert.Single(result.Meals);
        Assert.Equal(new DateTimeOffset(2026, 12, 25, 23, 58, 0, TimeSpan.FromHours(-3)), meal.StartedAtLocal);
        Assert.Equal(new DateTimeOffset(2026, 12, 26, 0, 3, 0, TimeSpan.FromHours(-3)), meal.EndedAtLocal);
    }

    [Fact]
    public async Task Meal_at_0001_local_counts_on_the_next_day()
    {
        var harness = new Harness();
        var started = Local(2026, 12, 26, 0, 1);
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var fromUtc = call.ArgAt<DateTimeOffset>(1);
                var toUtc = call.ArgAt<DateTimeOffset>(2);
                if (started >= fromUtc && started < toUtc)
                {
                    return [new StoredMeal(started, started.AddMinutes(5), 8.0m)];
                }

                return Array.Empty<StoredMeal>();
            });

        var firstDay = await harness.ExecuteAsync(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));
        Assert.Equal(0, firstDay.MealCount);
        Assert.Equal(0, Assert.Single(firstDay.Days).MealCount);

        var secondDay = await harness.ExecuteAsync(new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 26));
        Assert.Equal(1, secondDay.MealCount);
        Assert.Equal(new DateOnly(2026, 12, 26), Assert.Single(secondDay.Days).Date);
        Assert.Equal(8.0m, Assert.Single(secondDay.Meals).ConsumedGrams);
    }

    [Fact]
    public async Task Sao_Paulo_day_uses_UTC_bounds_0300Z_to_next_0300Z()
    {
        var harness = new Harness();
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        await harness.ExecuteAsync(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));

        await harness.Meals.Received(1).ListAsync(
            DeviceId,
            DateTimeOffset.Parse("2026-12-25T03:00:00Z", null, System.Globalization.DateTimeStyles.RoundtripKind),
            DateTimeOffset.Parse("2026-12-26T03:00:00Z", null, System.Globalization.DateTimeStyles.RoundtripKind),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Empty_day_returns_zero_counts()
    {
        var harness = new Harness();
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await harness.ExecuteAsync(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));

        Assert.Equal(0, result.MealCount);
        Assert.Equal(0m, result.TotalGrams);
        Assert.Empty(result.Meals);
        var day = Assert.Single(result.Days);
        Assert.Equal(new DateOnly(2026, 12, 25), day.Date);
        Assert.Equal(0, day.MealCount);
        Assert.Equal(0m, day.TotalGrams);
        Assert.Equal(new DateOnly(2026, 12, 25), result.TodayLocal);
        Assert.Equal("America/Sao_Paulo", result.TimeZone);
    }

    [Fact]
    public async Task Span_of_31_days_is_accepted()
    {
        var harness = new Harness();
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await harness.ExecuteAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(31, result.Days.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), result.Days[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 31), result.Days[^1].Date);
        Assert.All(result.Days, day =>
        {
            Assert.Equal(0, day.MealCount);
            Assert.Equal(0m, day.TotalGrams);
        });
    }

    [Fact]
    public async Task Span_of_32_days_is_rejected()
    {
        var harness = new Harness();

        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => harness.ExecuteAsync(new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1)));

        Assert.Contains("31", error.Message, StringComparison.Ordinal);
        await harness.Meals.DidNotReceive()
            .ListAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FromDate_after_toDate_is_rejected()
    {
        var harness = new Harness();

        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => harness.ExecuteAsync(new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 25)));

        Assert.Contains("fromDate", error.Message, StringComparison.Ordinal);
        await harness.Meals.DidNotReceive()
            .ListAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Range_includes_empty_days_between_meals()
    {
        var harness = new Harness();
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new StoredMeal(Local(2026, 12, 24, 8, 0), Local(2026, 12, 24, 8, 10), 10.0m),
                new StoredMeal(Local(2026, 12, 26, 18, 0), Local(2026, 12, 26, 18, 8), 7.5m)
            ]);

        var result = await harness.ExecuteAsync(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26));

        Assert.Equal(3, result.Days.Count);
        Assert.Equal(1, result.Days[0].MealCount);
        Assert.Equal(10.0m, result.Days[0].TotalGrams);
        Assert.Equal(0, result.Days[1].MealCount);
        Assert.Equal(0m, result.Days[1].TotalGrams);
        Assert.Equal(1, result.Days[2].MealCount);
        Assert.Equal(7.5m, result.Days[2].TotalGrams);
        Assert.Equal(2, result.MealCount);
        Assert.Equal(17.5m, result.TotalGrams);
    }

    private static DateTimeOffset Local(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, SaoPaulo.GetUtcOffset(new DateTime(year, month, day, hour, minute, 0)));

    private sealed class Harness
    {
        public Harness()
        {
            Clock = new FakeTimeProvider(NowUtc);
            UseCase = new GetMeals(Meals, Clock, SaoPaulo);
        }

        public IMealReadRepository Meals { get; } = Substitute.For<IMealReadRepository>();

        public FakeTimeProvider Clock { get; }

        public GetMeals UseCase { get; }

        public Task<GetMealsResult> ExecuteAsync(DateOnly fromDate, DateOnly toDate) =>
            UseCase.ExecuteAsync(DeviceId, fromDate, toDate, TestContext.Current.CancellationToken);
    }
}
