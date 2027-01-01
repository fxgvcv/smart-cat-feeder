using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;

namespace Feeder.Application.Queries;

/// <summary>
/// Loads one tare request by id. The MCP tare tool polls this until the result is stored.
/// </summary>
public sealed class GetTareRequest
{
    private readonly ITareRequestRepository _requests;

    public GetTareRequest(ITareRequestRepository requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        _requests = requests;
    }

    public Task<TareRequest?> ExecuteAsync(
        string requestId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        return _requests.GetAsync(requestId, cancellationToken);
    }
}
