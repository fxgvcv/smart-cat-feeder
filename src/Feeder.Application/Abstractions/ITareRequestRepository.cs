using Feeder.Domain.Entities;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Loads and stores remote tare requests.
/// </summary>
public interface ITareRequestRepository
{
    Task<TareRequest?> GetAsync(string requestId, CancellationToken cancellationToken);

    void Add(TareRequest request);

    void Update(TareRequest request);
}
