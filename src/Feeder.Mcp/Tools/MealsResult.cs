using System.Text.Json.Serialization;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Structured <c>get_meals</c> payload. Field names are snake_case.
/// </summary>
public sealed record MealsResult(
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("time_zone")] string TimeZone,
    [property: JsonPropertyName("today_local")] string TodayLocal,
    [property: JsonPropertyName("from_date")] string FromDate,
    [property: JsonPropertyName("to_date")] string ToDate,
    [property: JsonPropertyName("total_grams")] decimal TotalGrams,
    [property: JsonPropertyName("meal_count")] int MealCount,
    [property: JsonPropertyName("days")] IReadOnlyList<DailyMealsResult> Days,
    [property: JsonPropertyName("meals")] IReadOnlyList<MealResult> Meals);

/// <summary>
/// One local day in the <c>get_meals</c> range.
/// </summary>
public sealed record DailyMealsResult(
    [property: JsonPropertyName("date")] string Date,
    [property: JsonPropertyName("meal_count")] int MealCount,
    [property: JsonPropertyName("total_grams")] decimal TotalGrams);

/// <summary>
/// One meal in the <c>get_meals</c> result.
/// </summary>
public sealed record MealResult(
    [property: JsonPropertyName("started_at_local")] string StartedAtLocal,
    [property: JsonPropertyName("ended_at_local")] string EndedAtLocal,
    [property: JsonPropertyName("started_at_utc")] string StartedAtUtc,
    [property: JsonPropertyName("consumed_grams")] decimal ConsumedGrams);
