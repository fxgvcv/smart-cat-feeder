namespace Feeder.Domain.Services;

/// <summary>
/// Why a device is Offline or Unknown. Online evaluations have no reason.
/// </summary>
public enum PresenceReason
{
    LastWill,
    Silent,
    NeverSeen
}
