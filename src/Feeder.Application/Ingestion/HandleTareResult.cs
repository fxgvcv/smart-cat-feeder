using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;

namespace Feeder.Application.Ingestion;

/// <summary>
/// Applies a <c>cmd/tare/result</c> that arrived through ingestion.
/// Unknown request ids and device mismatches are ignored. Already completed requests are ignored (redelivery-safe).
/// </summary>
public sealed class HandleTareResult
{
    private readonly ITareRequestRepository _requests;
    private readonly IUnitOfWork _unitOfWork;

    public HandleTareResult(ITareRequestRepository requests, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        _requests = requests;
        _unitOfWork = unitOfWork;
    }

    public async Task<HandleTareResultOutcome> ExecuteAsync(
        string deviceId,
        string requestId,
        bool ok,
        DateTimeOffset timestamp,
        string? error,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

        var stored = await _requests.GetAsync(requestId, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return HandleTareResultOutcome.UnknownRequest;
        }

        if (!string.Equals(stored.DeviceId, deviceId, StringComparison.Ordinal))
        {
            return HandleTareResultOutcome.DeviceMismatch;
        }

        if (stored.Status != TareRequestStatus.Pending)
        {
            return HandleTareResultOutcome.AlreadyCompleted;
        }

        if (ok)
        {
            stored.CompleteSucceeded(timestamp);
        }
        else
        {
            var errorCode = string.IsNullOrWhiteSpace(error) ? "UNKNOWN" : error;
            stored.CompleteFailed(timestamp, errorCode);
        }

        _requests.Update(stored);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return HandleTareResultOutcome.Applied;
    }
}
