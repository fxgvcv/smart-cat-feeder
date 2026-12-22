using Feeder.Domain.Entities;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Loads and stores the last status message per device.
/// </summary>
public interface IDeviceStatusRepository
{
    /// <summary>
    /// Returns the stored status, or <see langword="null"/> when the device has never reported.
    /// </summary>
    Task<DeviceStatus?> GetAsync(string deviceId, CancellationToken cancellationToken);

    /// <summary>
    /// Records <paramref name="status"/> to persist with this unit of work.
    /// Callers decide whether the status is newer than what is stored.
    /// </summary>
    void Upsert(DeviceStatus status);
}
