using Feeder.Domain.Entities;

namespace Feeder.Domain.Services;

/// <summary>
/// Evaluates online/offline presence at query time from the last stored status.
/// Presence is not persisted; ingestion keeps only the last status row.
/// </summary>
public static class DevicePresence
{
    /// <summary>
    /// Evaluates presence for <paramref name="status"/> at <paramref name="now"/>.
    /// </summary>
    public static PresenceEvaluation Evaluate(
        DeviceStatus? status,
        DateTimeOffset now,
        PresenceThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);

        if (status is null)
        {
            return new PresenceEvaluation(Presence.Unknown, PresenceReason.NeverSeen);
        }

        if (status.IsLastWill)
        {
            return new PresenceEvaluation(Presence.Offline, PresenceReason.LastWill);
        }

        var offlineAfter = TimeSpan.FromSeconds(thresholds.OfflineAfterSeconds);
        if (now - status.LastSeenAt >= offlineAfter)
        {
            return new PresenceEvaluation(Presence.Offline, PresenceReason.Silent);
        }

        return new PresenceEvaluation(Presence.Online, Reason: null);
    }
}

/// <summary>
/// Result of <see cref="DevicePresence.Evaluate"/>.
/// </summary>
public sealed record PresenceEvaluation(Presence Presence, PresenceReason? Reason);
