namespace LocalEventGrid;

/// <summary>
/// Topics that the cloud Event Grid namespace routes toward Event Hubs.
/// </summary>
internal static class MqttRouteFilter
{
    public static bool ShouldForward(string? topic)
    {
        if (string.IsNullOrEmpty(topic))
        {
            return false;
        }

        var parts = topic.Split('/');
        if (parts.Length == 3
            && parts[0] == "feeder"
            && parts[1].Length > 0
            && (parts[2] == "telemetry" || parts[2] == "status"))
        {
            return true;
        }

        return parts.Length == 5
            && parts[0] == "feeder"
            && parts[1].Length > 0
            && parts[2] == "cmd"
            && parts[3] == "tare"
            && parts[4] == "result";
    }
}
