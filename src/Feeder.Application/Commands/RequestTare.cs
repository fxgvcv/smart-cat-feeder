using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;

namespace Feeder.Application.Commands;

/// <summary>
/// Creates a pending tare request, then publishes the command.
/// If publishing throws, the request is marked failed with <see cref="TareRequest.PublishFailedErrorCode"/> and the exception is rethrown.
/// The Commands Function only publishes; the device result returns through ingestion.
/// </summary>
public sealed class RequestTare
{
    private readonly ITareRequestRepository _requests;
    private readonly ITareCommandPublisher _publisher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RequestTare(
        ITareRequestRepository requests,
        ITareCommandPublisher publisher,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(publisher);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _requests = requests;
        _publisher = publisher;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<TareRequest> ExecuteAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var request = new TareRequest(
            Guid.NewGuid().ToString("D"),
            deviceId,
            _timeProvider.GetUtcNow());

        _requests.Add(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _publisher.PublishAsync(deviceId, request.RequestId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            request.CompleteFailed(_timeProvider.GetUtcNow(), TareRequest.PublishFailedErrorCode);
            _requests.Update(request);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        return request;
    }
}
