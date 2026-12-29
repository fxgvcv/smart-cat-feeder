using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Loads and stores tare request rows.
/// </summary>
public sealed class TareRequestRepository : ITareRequestRepository
{
    private readonly FeederDbContext _db;

    public TareRequestRepository(FeederDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    /// <inheritdoc />
    public async Task<TareRequest?> GetAsync(string requestId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

        // MCP polls this on one scoped DbContext while ingestion updates the row.
        // Tracking would keep returning the first Pending snapshot.
        var row = await _db.TareRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(request => request.RequestId == requestId, cancellationToken)
            .ConfigureAwait(false);
        return row is null ? null : ToDomain(row);
    }

    /// <inheritdoc />
    public void Add(TareRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _db.TareRequests.Add(ToRow(request));
    }

    /// <inheritdoc />
    public void Update(TareRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tracked = _db.TareRequests.Local.FirstOrDefault(row => row.RequestId == request.RequestId);
        if (tracked is null)
        {
            tracked = _db.TareRequests.Find(request.RequestId)
                ?? throw new InvalidOperationException($"Tare request '{request.RequestId}' is not stored.");
        }

        tracked.Status = request.Status.ToString();
        tracked.CompletedAt = request.CompletedAt;
        tracked.ErrorCode = request.ErrorCode;
    }

    private static TareRequest ToDomain(TareRequestRow row) =>
        new(
            row.RequestId,
            row.DeviceId,
            row.RequestedAt,
            Enum.Parse<TareRequestStatus>(row.Status),
            row.CompletedAt,
            row.ErrorCode);

    private static TareRequestRow ToRow(TareRequest request) =>
        new()
        {
            RequestId = request.RequestId,
            DeviceId = request.DeviceId,
            RequestedAt = request.RequestedAt,
            Status = request.Status.ToString(),
            CompletedAt = request.CompletedAt,
            ErrorCode = request.ErrorCode
        };
}
