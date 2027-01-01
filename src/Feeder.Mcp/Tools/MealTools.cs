using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Feeder.Application.Queries;
using Feeder.Domain.ValueObjects;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Read-only MCP tool that lists meals through <see cref="GetMeals"/>.
/// </summary>
[McpServerToolType]
public sealed class MealTools
{
    internal const string ToolDescription =
        "Lists meals for a cat feeder over local calendar days. " +
        "A local day runs from 00:00 to 24:00 in the configured time zone (America/Sao_Paulo unless overridden). " +
        "A meal belongs to the local day in which it started, so a meal from 23:58 to 00:03 counts on the first day. " +
        "Counts meals of 5 g or more. Small nibbles more than 5 minutes apart are not counted as meals (accepted in v1). Meal end times have 5-minute resolution. " +
        "Returns per-day meal count and total grams, including days with no meals, plus each meal's start and end times. " +
        "Optional device_id defaults to the configured feeder (feeder-01 unless overridden) and must match feeder-NN. " +
        "Optional date is YYYY-MM-DD, today, or yesterday (default today). " +
        "Optional to_date is an inclusive YYYY-MM-DD end date (default = date). The range may span at most 31 days.";

    private static readonly JsonSerializerOptions StructuredJson = new()
    {
        PropertyNamingPolicy = null
    };

    private readonly GetMeals _getMeals;
    private readonly McpOptions _options;

    public MealTools(GetMeals getMeals, McpOptions options)
    {
        ArgumentNullException.ThrowIfNull(getMeals);
        ArgumentNullException.ThrowIfNull(options);
        _getMeals = getMeals;
        _options = options;
    }

    [McpServerTool(Name = "get_meals", ReadOnly = true, UseStructuredContent = true, OutputSchemaType = typeof(MealsResult))]
    [Description(ToolDescription)]
    public async Task<CallToolResult> GetMealsAsync(
        [Description("Device identifier in feeder-NN form, for example feeder-01. Omit to use the configured default device.")]
        string? device_id = null,
        [Description("Local date as YYYY-MM-DD, today, or yesterday. Omit for today in the configured time zone.")]
        string? date = null,
        [Description("Inclusive end date as YYYY-MM-DD. Omit to use date.")]
        string? to_date = null,
        CancellationToken cancellationToken = default)
    {
        var deviceId = string.IsNullOrWhiteSpace(device_id) ? _options.DefaultDeviceId : device_id;
        if (!DeviceIdFormat.IsValid(deviceId))
        {
            throw new McpException(
                $"device_id must match feeder-NN (for example feeder-01). Received '{deviceId}'.");
        }

        var today = _getMeals.TodayLocal();
        var fromDate = ParseDate(date, today, allowRelative: true, parameterName: "date");
        var toDate = string.IsNullOrWhiteSpace(to_date)
            ? fromDate
            : ParseDate(to_date, today, allowRelative: false, parameterName: "to_date");

        GetMealsResult meals;
        try
        {
            meals = await _getMeals
                .ExecuteAsync(deviceId, fromDate, toDate, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ArgumentException ex)
        {
            throw new McpException(ex.Message);
        }

        var result = Map(meals);
        var structured = JsonSerializer.SerializeToElement(result, StructuredJson);

        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = FormatText(result) }],
            StructuredContent = structured
        };
    }

    internal static DateOnly ParseDate(
        string? value,
        DateOnly today,
        bool allowRelative,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (parameterName == "date")
            {
                return today;
            }

            throw new McpException($"{parameterName} must be YYYY-MM-DD.");
        }

        var trimmed = value.Trim();
        if (allowRelative)
        {
            if (trimmed.Equals("today", StringComparison.OrdinalIgnoreCase))
            {
                return today;
            }

            if (trimmed.Equals("yesterday", StringComparison.OrdinalIgnoreCase))
            {
                return today.AddDays(-1);
            }
        }

        if (DateOnly.TryParseExact(
                trimmed,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        var expected = allowRelative
            ? "YYYY-MM-DD, today, or yesterday"
            : "YYYY-MM-DD";
        throw new McpException($"{parameterName} must be {expected}. Received '{value}'.");
    }

    internal static MealsResult Map(GetMealsResult meals) =>
        new(
            meals.DeviceId,
            meals.TimeZone,
            FormatDate(meals.TodayLocal),
            FormatDate(meals.FromDate),
            FormatDate(meals.ToDate),
            meals.TotalGrams,
            meals.MealCount,
            meals.Days.Select(day => new DailyMealsResult(
                FormatDate(day.Date),
                day.MealCount,
                day.TotalGrams)).ToList(),
            meals.Meals.Select(meal => new MealResult(
                FormatLocal(meal.StartedAtLocal),
                FormatLocal(meal.EndedAtLocal),
                FormatUtc(meal.StartedAtUtc),
                meal.ConsumedGrams)).ToList());

    internal static string FormatText(MealsResult result)
    {
        var mealWord = result.MealCount == 1 ? "meal" : "meals";
        var grams = result.TotalGrams.ToString("0.0", CultureInfo.InvariantCulture);
        if (result.FromDate == result.ToDate)
        {
            return $"{result.DeviceId} ate {grams} g across {result.MealCount} {mealWord} on {result.FromDate}.";
        }

        return $"{result.DeviceId} ate {grams} g across {result.MealCount} {mealWord} from {result.FromDate} to {result.ToDate}.";
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatLocal(DateTimeOffset value) =>
        value.ToString("O", CultureInfo.InvariantCulture);

    private static string FormatUtc(DateTimeOffset value) =>
        value.ToUniversalTime().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
}
