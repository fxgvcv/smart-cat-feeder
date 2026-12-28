namespace Feeder.Application.Queries;

/// <summary>
/// Meals grouped by local calendar day for one device.
/// </summary>
public sealed record GetMealsResult(
    string DeviceId,
    string TimeZone,
    DateOnly TodayLocal,
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalGrams,
    int MealCount,
    IReadOnlyList<DailyMealSummary> Days,
    IReadOnlyList<MealDetail> Meals);

/// <summary>
/// Meal count and grams for one local day, including days with no meals.
/// </summary>
public sealed record DailyMealSummary(
    DateOnly Date,
    int MealCount,
    decimal TotalGrams);

/// <summary>
/// One meal with start and end converted to the configured time zone.
/// </summary>
public sealed record MealDetail(
    DateTimeOffset StartedAtLocal,
    DateTimeOffset EndedAtLocal,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset EndedAtUtc,
    decimal ConsumedGrams);
