using Feeder.Application.Abstractions;
using Feeder.Domain.Services;

namespace Feeder.Application.Queries;

/// <summary>
/// Evaluates device presence at query time from the last stored status.
/// </summary>
public sealed class GetDevicePresence
{
    private readonly IDeviceStatusRepository _statuses;
    private readonly TimeProvider _timeProvider;
    private readonly PresenceThresholds _thresholds;

    public GetDevicePresence(
        IDeviceStatusRepository statuses,
        TimeProvider timeProvider,
        PresenceThresholds? thresholds = null)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _statuses = statuses;
        _timeProvider = timeProvider;
        _thresholds = thresholds ?? new PresenceThresholds();
    }

    public PresenceThresholds Thresholds => _thresholds;

    public async Task<DevicePresenceResult> ExecuteAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var status = await _statuses.GetAsync(deviceId, cancellationToken).ConfigureAwait(false);
        var evaluation = DevicePresence.Evaluate(status, _timeProvider.GetUtcNow(), _thresholds);

        return new DevicePresenceResult(
            evaluation.Presence,
            evaluation.Reason,
            status?.LastSeenAt,
            status?.IsLastWill,
            status?.Firmware,
            status?.UptimeSeconds,
            status?.Rssi,
            status?.CalibrationFactor,
            status?.LastTareAt,
            status?.TimeSynced,
            status?.DeviceTimestamp);
    }
}
