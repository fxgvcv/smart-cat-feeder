namespace Feeder.Domain.Entities;

/// <summary>
/// One remote tare request. Completing a request that is not <see cref="TareRequestStatus.Pending"/> does nothing.
/// </summary>
public sealed class TareRequest
{
    public const int RequestIdMaxLength = 36;
    public const string PublishFailedErrorCode = "PUBLISH_FAILED";

    public TareRequest(
        string requestId,
        string deviceId,
        DateTimeOffset requestedAt,
        TareRequestStatus status = TareRequestStatus.Pending,
        DateTimeOffset? completedAt = null,
        string? errorCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        if (requestId.Length > RequestIdMaxLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestId),
                requestId.Length,
                $"RequestId must be at most {RequestIdMaxLength} characters.");
        }

        RequestId = requestId;
        DeviceId = deviceId;
        RequestedAt = requestedAt;
        Status = status;
        CompletedAt = completedAt;
        ErrorCode = errorCode;
    }

    public string RequestId { get; }

    public string DeviceId { get; }

    public DateTimeOffset RequestedAt { get; }

    public TareRequestStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? ErrorCode { get; private set; }

    /// <summary>
    /// Marks the request succeeded. A request that is not pending is left unchanged.
    /// </summary>
    public void CompleteSucceeded(DateTimeOffset completedAt)
    {
        if (Status != TareRequestStatus.Pending)
        {
            return;
        }

        Status = TareRequestStatus.Succeeded;
        CompletedAt = completedAt;
        ErrorCode = null;
    }

    /// <summary>
    /// Marks the request failed. A request that is not pending is left unchanged.
    /// </summary>
    public void CompleteFailed(DateTimeOffset completedAt, string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        if (Status != TareRequestStatus.Pending)
        {
            return;
        }

        Status = TareRequestStatus.Failed;
        CompletedAt = completedAt;
        ErrorCode = errorCode;
    }
}
