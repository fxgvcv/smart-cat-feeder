using System.Text.RegularExpressions;

namespace Feeder.Domain.ValueObjects;

/// <summary>
/// Contract device identifiers: <c>feeder-NN</c> (two digits), for example <c>feeder-01</c>.
/// </summary>
public static partial class DeviceIdFormat
{
    [GeneratedRegex(@"^feeder-\d{2}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Pattern();

    public static bool IsValid(string? deviceId) =>
        !string.IsNullOrWhiteSpace(deviceId) && Pattern().IsMatch(deviceId);
}
