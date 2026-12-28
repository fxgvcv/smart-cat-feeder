using System.Text.Json;
using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Feeder.Mcp;
using Feeder.Mcp.Tools;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace Feeder.Mcp.Tests;

public sealed class GetMealsToolTests
{
    private const string DeviceId = "feeder-01";
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    [Fact]
    public async Task Maps_structured_meals_for_an_explicit_date()
    {
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-25T15:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));
        var started = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([new StoredMeal(started, started.AddMinutes(8), 12.0m)]);

        var call = await harness.CallAsync(date: "2026-12-25");
        var result = Read(call);

        Assert.NotEqual(true, call.IsError);
        Assert.Equal(DeviceId, result.DeviceId);
        Assert.Equal("America/Sao_Paulo", result.TimeZone);
        Assert.Equal("2026-12-25", result.TodayLocal);
        Assert.Equal("2026-12-25", result.FromDate);
        Assert.Equal("2026-12-25", result.ToDate);
        Assert.Equal(12.0m, result.TotalGrams);
        Assert.Equal(1, result.MealCount);
        var day = Assert.Single(result.Days);
        Assert.Equal("2026-12-25", day.Date);
        Assert.Equal(1, day.MealCount);
        var meal = Assert.Single(result.Meals);
        Assert.Equal("2026-12-25T09:00:00.0000000-03:00", meal.StartedAtLocal);
        Assert.Equal("2026-12-25T09:08:00.0000000-03:00", meal.EndedAtLocal);
        Assert.Equal("2026-12-25T12:00:00.0000000Z", meal.StartedAtUtc);
        Assert.Equal(12.0m, meal.ConsumedGrams);
        Assert.Equal("feeder-01 ate 12.0 g across 1 meal on 2026-12-25.", Text(call));
    }

    [Fact]
    public async Task Today_and_yesterday_use_the_configured_time_zone()
    {
        // 02:00Z on 26 Dec is still 25 Dec 23:00 in America/Sao_Paulo.
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-26T02:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        var today = Read(await harness.CallAsync());
        Assert.Equal("2026-12-25", today.TodayLocal);
        Assert.Equal("2026-12-25", today.FromDate);
        Assert.Equal("2026-12-25", today.ToDate);

        var namedToday = Read(await harness.CallAsync(date: "today"));
        Assert.Equal("2026-12-25", namedToday.FromDate);

        var yesterday = Read(await harness.CallAsync(date: "yesterday"));
        Assert.Equal("2026-12-25", yesterday.TodayLocal);
        Assert.Equal("2026-12-24", yesterday.FromDate);
        Assert.Equal("2026-12-24", yesterday.ToDate);
    }

    [Fact]
    public async Task Invalid_date_is_a_tool_error()
    {
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-25T15:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));

        var error = await Assert.ThrowsAsync<McpException>(
            () => harness.CallAsync(date: "25-12-2026"));

        Assert.Contains("YYYY-MM-DD", error.Message, StringComparison.Ordinal);
        await harness.Meals.DidNotReceive()
            .ListAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invalid_to_date_is_a_tool_error()
    {
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-25T15:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));

        var error = await Assert.ThrowsAsync<McpException>(
            () => harness.CallAsync(date: "2026-12-25", toDate: "tomorrow"));

        Assert.Contains("to_date", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_device_id_is_a_tool_error()
    {
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-25T15:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));

        var error = await Assert.ThrowsAsync<McpException>(
            () => harness.CallAsync(deviceId: "feeder-1"));

        Assert.Contains("feeder-NN", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Omitted_device_id_uses_the_configured_default()
    {
        var harness = new Harness(
            DateTimeOffset.Parse(
                "2026-12-25T15:00:00Z",
                null,
                System.Globalization.DateTimeStyles.RoundtripKind),
            defaultDeviceId: "feeder-02");
        harness.Meals.ListAsync(
                "feeder-02",
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        var result = Read(await harness.CallAsync(deviceId: null, date: "2026-12-25"));

        Assert.Equal("feeder-02", result.DeviceId);
        await harness.Meals.Received(1).ListAsync(
            "feeder-02",
            Arg.Any<DateTimeOffset>(),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Range_query_uses_to_date()
    {
        var harness = new Harness(DateTimeOffset.Parse(
            "2026-12-25T15:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind));
        harness.Meals.ListAsync(
                DeviceId,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns([]);

        var result = Read(await harness.CallAsync(date: "2026-12-24", toDate: "2026-12-25"));

        Assert.Equal("2026-12-24", result.FromDate);
        Assert.Equal("2026-12-25", result.ToDate);
        Assert.Equal(2, result.Days.Count);
        Assert.Equal("feeder-01 ate 0.0 g across 0 meals from 2026-12-24 to 2026-12-25.", Text(await harness.CallAsync(date: "2026-12-24", toDate: "2026-12-25")));
    }

    private static MealsResult Read(CallToolResult call)
    {
        Assert.NotNull(call.StructuredContent);
        return call.StructuredContent.Value.Deserialize<MealsResult>()
            ?? throw new InvalidOperationException("Structured content was empty.");
    }

    private static string Text(CallToolResult call) =>
        Assert.IsType<TextContentBlock>(Assert.Single(call.Content)).Text;

    private sealed class Harness
    {
        public Harness(DateTimeOffset now, string defaultDeviceId = DeviceId)
        {
            Clock = new FakeTimeProvider(now);
            var getMeals = new GetMeals(Meals, Clock, SaoPaulo);
            Tools = new MealTools(getMeals, new McpOptions { DefaultDeviceId = defaultDeviceId });
        }

        public IMealReadRepository Meals { get; } = Substitute.For<IMealReadRepository>();

        public FakeTimeProvider Clock { get; }

        public MealTools Tools { get; }

        public Task<CallToolResult> CallAsync(
            string? deviceId = DeviceId,
            string? date = null,
            string? toDate = null) =>
            Tools.GetMealsAsync(deviceId, date, toDate, TestContext.Current.CancellationToken);
    }
}
