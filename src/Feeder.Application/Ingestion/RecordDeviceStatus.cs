using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;

namespace Feeder.Application.Ingestion;

/// <summary>
/// Stores a device status when its Event Hubs enqueue time is newer than the row already stored.
/// Older or equal enqueue times are ignored (redelivery-safe). One <see cref="IUnitOfWork.SaveChangesAsync"/> per call when stored.
/// A Last Will that arrives after a stored status keeps that row's informative fields and updates only
/// <see cref="DeviceStatus.IsLastWill"/> and <see cref="DeviceStatus.LastSeenAt"/>. A Last Will for a never-seen
/// device is stored as received (informative fields null).
/// </summary>
public sealed class RecordDeviceStatus
{
    private readonly IDeviceStatusRepository _statuses;
    private readonly IUnitOfWork _unitOfWork;

    public RecordDeviceStatus(IDeviceStatusRepository statuses, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        _statuses = statuses;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Persists <paramref name="status"/> when <paramref name="enqueuedAt"/> is strictly newer
    /// than the stored <see cref="DeviceStatus.LastSeenAt"/>.
    /// </summary>
    public async Task ExecuteAsync(
        string deviceId,
        DeviceStatus status,
        DateTimeOffset enqueuedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(status);

        if (!string.Equals(status.DeviceId, deviceId, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "status.DeviceId must match deviceId.",
                nameof(status));
        }

        var incoming = status with { LastSeenAt = enqueuedAt };

        var stored = await _statuses.GetAsync(deviceId, cancellationToken).ConfigureAwait(false);
        if (stored is not null && incoming.LastSeenAt <= stored.LastSeenAt)
        {
            return;
        }

        var toStore = incoming;
        if (incoming.IsLastWill && stored is not null)
        {
            toStore = stored with
            {
                LastSeenAt = incoming.LastSeenAt,
                IsLastWill = true
            };
        }

        _statuses.Upsert(toStore);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
