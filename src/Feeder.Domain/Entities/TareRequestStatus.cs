namespace Feeder.Domain.Entities;

/// <summary>
/// Lifecycle of a remote tare request.
/// </summary>
public enum TareRequestStatus
{
    Pending,
    Succeeded,
    Failed
}
