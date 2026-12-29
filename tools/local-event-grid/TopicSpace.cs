namespace LocalEventGrid;

/// <summary>
/// Local imitation of Event Grid topic spaces.
/// Devices publish only to their own telemetry, status, and tare result topics.
/// The service client <c>feeder-commands</c> publishes only to <c>feeder/+/cmd/tare</c>.
/// </summary>
internal static class TopicSpace
{
    public const string CommandsClientId = "feeder-commands";

    public static bool TryAuthorizePublish(string? clientId, string? topic, out string reason)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            reason = "Client id is empty; publishes must use feeder/{clientId}/...";
            return false;
        }

        if (clientId.Contains('/', StringComparison.Ordinal))
        {
            reason = $"Client id '{clientId}' contains '/'; it cannot form a topic space.";
            return false;
        }

        if (string.Equals(clientId, CommandsClientId, StringComparison.Ordinal))
        {
            return TryAuthorizeCommandsPublish(topic, out reason);
        }

        return TryAuthorizeDevicePublish(clientId, topic, out reason);
    }

    private static bool TryAuthorizeCommandsPublish(string? topic, out string reason)
    {
        if (IsTareCommandTopic(topic))
        {
            reason = string.Empty;
            return true;
        }

        reason = $"Client '{CommandsClientId}' may only publish to feeder/+/cmd/tare; rejected topic '{topic}'.";
        return false;
    }

    private static bool TryAuthorizeDevicePublish(string clientId, string? topic, out string reason)
    {
        if (string.IsNullOrEmpty(topic))
        {
            reason = $"Client '{clientId}' may only publish to feeder/{clientId}/telemetry, status, or cmd/tare/result; rejected topic '{topic}'.";
            return false;
        }

        var telemetry = $"feeder/{clientId}/telemetry";
        var status = $"feeder/{clientId}/status";
        var tareResult = $"feeder/{clientId}/cmd/tare/result";
        if (topic == telemetry || topic == status || topic == tareResult)
        {
            reason = string.Empty;
            return true;
        }

        reason = $"Client '{clientId}' may only publish to feeder/{clientId}/telemetry, status, or cmd/tare/result; rejected topic '{topic}'.";
        return false;
    }

    private static bool IsTareCommandTopic(string? topic)
    {
        if (string.IsNullOrEmpty(topic))
        {
            return false;
        }

        var parts = topic.Split('/');
        return parts.Length == 4
            && parts[0] == "feeder"
            && parts[1].Length > 0
            && parts[2] == "cmd"
            && parts[3] == "tare";
    }
}
