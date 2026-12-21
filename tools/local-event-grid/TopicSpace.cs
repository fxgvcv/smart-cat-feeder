namespace LocalEventGrid;

/// <summary>
/// Local imitation of Event Grid topic spaces: a client may publish only under
/// <c>feeder/{client id}/...</c>.
/// </summary>
internal static class TopicSpace
{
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

        var prefix = $"feeder/{clientId}/";
        if (string.IsNullOrEmpty(topic) || !topic.StartsWith(prefix, StringComparison.Ordinal))
        {
            reason = $"Client '{clientId}' may only publish to {prefix}...; rejected topic '{topic}'.";
            return false;
        }

        reason = string.Empty;
        return true;
    }
}
