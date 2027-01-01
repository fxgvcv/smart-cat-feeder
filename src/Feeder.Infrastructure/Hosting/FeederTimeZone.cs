namespace Feeder.Infrastructure.Hosting;

/// <summary>
/// Resolves the single configured IANA time zone used for local meal days.
/// </summary>
public static class FeederTimeZone
{
    public const string ConfigurationKey = "Feeder:TimeZone";

    public const string DefaultId = "America/Sao_Paulo";

    /// <summary>
    /// Resolves <paramref name="timeZoneId"/>, or <see cref="DefaultId"/> when omitted.
    /// </summary>
    public static TimeZoneInfo Resolve(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultId : timeZoneId.Trim();
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new InvalidOperationException(
                $"Feeder:TimeZone '{id}' is not a valid IANA time zone id.",
                ex);
        }
    }
}
