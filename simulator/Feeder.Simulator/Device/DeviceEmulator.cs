namespace Feeder.Simulator.Device;

/// <summary>
/// Pure ESP32 telemetry/status policy: stable threshold, publish delta, stable transition, heartbeat, seq.
/// Uses wall-clock timestamps from the caller (real <see cref="TimeProvider"/>).
/// </summary>
public sealed class DeviceEmulator
{
    public const decimal StableDeltaGrams = 2.0m;
    public const decimal PublishDeltaGrams = 3.0m;

    private readonly TimeSpan _heartbeat;
    private readonly DateTimeOffset _bootAt;
    private decimal? _previousSampleWeight;
    private decimal? _lastPublishedWeight;
    private bool _lastPublishedWasUnstable;
    private DateTimeOffset? _lastTelemetryAt;
    private DateTimeOffset? _lastStatusAt;
    private int _nextSeq;
    private long _lastTareTs;

    public DeviceEmulator(DateTimeOffset bootAt, TimeSpan heartbeat)
    {
        if (heartbeat <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(heartbeat));
        }

        _bootAt = bootAt;
        _heartbeat = heartbeat;
    }

    public int NextSequence => _nextSeq;

    public long LastTareTs => _lastTareTs;

    /// <summary>
    /// Records a tare. Following telemetry and status include <c>last_tare_ts</c>.
    /// The next sample publishes because the last published weight is cleared.
    /// </summary>
    public void ApplyTare(DateTimeOffset timestamp)
    {
        _lastTareTs = timestamp.ToUnixTimeMilliseconds();
        _lastPublishedWeight = null;
        _previousSampleWeight = null;
    }

    public SampleDecision ProcessSample(DateTimeOffset timestamp, decimal measuredWeightGrams)
    {
        var stable = _previousSampleWeight is null
            || Math.Abs(measuredWeightGrams - _previousSampleWeight.Value) < StableDeltaGrams;
        _previousSampleWeight = measuredWeightGrams;

        var dueToDelta = _lastPublishedWeight is null
            || Math.Abs(measuredWeightGrams - _lastPublishedWeight.Value) >= PublishDeltaGrams;
        var dueToStableTransition = _lastPublishedWeight is not null
            && _lastPublishedWasUnstable
            && stable;
        var dueToHeartbeat = _lastTelemetryAt is null
            || timestamp - _lastTelemetryAt.Value >= _heartbeat;

        TelemetryPayload? telemetry = null;
        if (dueToDelta || dueToStableTransition || dueToHeartbeat)
        {
            var seq = _nextSeq++;
            var rounded = Math.Round(measuredWeightGrams, 1, MidpointRounding.AwayFromZero);
            telemetry = new TelemetryPayload(
                timestamp.ToUnixTimeMilliseconds(),
                rounded,
                stable,
                seq,
                _lastTareTs == 0 ? null : _lastTareTs);
            _lastPublishedWeight = rounded;
            _lastPublishedWasUnstable = !stable;
            _lastTelemetryAt = timestamp;
        }

        StatusPayload? status = null;
        if (_lastStatusAt is null || timestamp - _lastStatusAt.Value >= _heartbeat)
        {
            status = BuildStatus(timestamp);
            _lastStatusAt = timestamp;
        }

        return new SampleDecision(telemetry, status);
    }

    /// <summary>
    /// Status retained publish at connect (and later via heartbeat inside <see cref="ProcessSample"/>).
    /// </summary>
    public StatusPayload CreateConnectStatus(DateTimeOffset timestamp)
    {
        var status = BuildStatus(timestamp);
        _lastStatusAt = timestamp;
        return status;
    }

    private StatusPayload BuildStatus(DateTimeOffset timestamp)
    {
        var uptime = (int)Math.Max(0, (timestamp - _bootAt).TotalSeconds);
        return StatusPayload.OnlineStatus(timestamp.ToUnixTimeMilliseconds(), uptime, _lastTareTs);
    }
}

public sealed record SampleDecision(TelemetryPayload? Telemetry, StatusPayload? Status);
