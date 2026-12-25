using Feeder.Application.Abstractions;

namespace Feeder.Application.Queries;

/// <summary>
/// Lists meals for a device over an inclusive local-date range.
/// A meal belongs to the local day in which it started.
/// </summary>
public sealed class GetMeals
{
    public const int MaxSpanDays = 31;

    private readonly IMealReadRepository _meals;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public GetMeals(
        IMealReadRepository meals,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(timeZone);

        _meals = meals;
        _timeProvider = timeProvider;
        _timeZone = timeZone;
    }

    public TimeZoneInfo TimeZone => _timeZone;

    public DateOnly TodayLocal()
    {
        var localNow = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(localNow.DateTime);
    }

    public async Task<GetMealsResult> ExecuteAsync(
        string deviceId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        if (fromDate > toDate)
        {
            throw new ArgumentException(
                $"fromDate ({fromDate:yyyy-MM-dd}) must be on or before toDate ({toDate:yyyy-MM-dd}).",
                nameof(fromDate));
        }

        var spanDays = toDate.DayNumber - fromDate.DayNumber + 1;
        if (spanDays > MaxSpanDays)
        {
            throw new ArgumentException(
                $"Date span must be at most {MaxSpanDays} days. Received {spanDays} days from {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}.",
                nameof(toDate));
        }

        var fromUtc = StartOfLocalDayUtc(fromDate);
        var toUtc = StartOfLocalDayUtc(toDate.AddDays(1));
        var stored = await _meals
            .ListAsync(deviceId, fromUtc, toUtc, cancellationToken)
            .ConfigureAwait(false);

        var details = stored
            .Select(ToDetail)
            .ToList();

        var byDay = details
            .GroupBy(meal => DateOnly.FromDateTime(meal.StartedAtLocal.DateTime))
            .ToDictionary(group => group.Key, group => group.ToList());

        var days = new List<DailyMealSummary>(spanDays);
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            if (byDay.TryGetValue(date, out var dayMeals))
            {
                days.Add(new DailyMealSummary(
                    date,
                    dayMeals.Count,
                    dayMeals.Sum(meal => meal.ConsumedGrams)));
            }
            else
            {
                days.Add(new DailyMealSummary(date, 0, 0m));
            }
        }

        return new GetMealsResult(
            deviceId,
            _timeZone.Id,
            TodayLocal(),
            fromDate,
            toDate,
            details.Sum(meal => meal.ConsumedGrams),
            details.Count,
            days,
            details);
    }

    private MealDetail ToDetail(StoredMeal meal)
    {
        var startedUtc = meal.StartedAt.ToUniversalTime();
        var endedUtc = meal.EndedAt.ToUniversalTime();
        return new MealDetail(
            TimeZoneInfo.ConvertTime(startedUtc, _timeZone),
            TimeZoneInfo.ConvertTime(endedUtc, _timeZone),
            startedUtc,
            endedUtc,
            meal.ConsumedGrams);
    }

    private DateTimeOffset StartOfLocalDayUtc(DateOnly date)
    {
        var localMidnight = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(localMidnight, _timeZone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }
}
