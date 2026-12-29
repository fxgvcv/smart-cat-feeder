using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;

namespace Feeder.Application.Commands;

/// <summary>
/// Checks presence, asks the Commands Function to publish <c>cmd/tare</c>, then polls
/// <see cref="GetTareRequest"/> until the result is stored or the wait expires.
/// The result returns through ingestion. An offline or unknown device is not sent a command:
/// with clean MQTT sessions that device would never receive it. That check is correctness, not a safety lock.
/// </summary>
public sealed class TareScale
{
    private readonly GetDevicePresence _getDevicePresence;
    private readonly GetTareRequest _getTareRequest;
    private readonly ICommandsTareClient _commands;
    private readonly TimeProvider _timeProvider;
    private readonly TareScaleOptions _options;

    public TareScale(
        GetDevicePresence getDevicePresence,
        GetTareRequest getTareRequest,
        ICommandsTareClient commands,
        TimeProvider timeProvider,
        TareScaleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(getDevicePresence);
        ArgumentNullException.ThrowIfNull(getTareRequest);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _getDevicePresence = getDevicePresence;
        _getTareRequest = getTareRequest;
        _commands = commands;
        _timeProvider = timeProvider;
        _options = options ?? new TareScaleOptions();
        if (_options.WaitSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                _options.WaitSeconds,
                "WaitSeconds must be greater than zero.");
        }

        if (_options.PollInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                _options.PollInterval,
                "PollInterval must be greater than zero.");
        }
    }

    public TareScaleOptions Options => _options;

    public async Task<TareScaleResult> ExecuteAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        var started = _timeProvider.GetUtcNow();
        var presence = await _getDevicePresence
            .ExecuteAsync(deviceId, cancellationToken)
            .ConfigureAwait(false);

        if (presence.Presence is Presence.Offline or Presence.Unknown)
        {
            return NotSent(deviceId, presence.Presence, started);
        }

        var requestId = await _commands
            .RequestTareAsync(deviceId, cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(requestId))
        {
            throw new CommandsTareException("Commands Function returned an empty request_id.");
        }

        var deadline = started + TimeSpan.FromSeconds(_options.WaitSeconds);
        while (true)
        {
            var stored = await _getTareRequest
                .ExecuteAsync(requestId, cancellationToken)
                .ConfigureAwait(false);
            if (stored is not null && stored.Status == TareRequestStatus.Succeeded)
            {
                return Complete(deviceId, requestId, TareScaleOutcome.Succeeded, errorCode: null, started);
            }

            if (stored is not null && stored.Status == TareRequestStatus.Failed)
            {
                return Complete(deviceId, requestId, TareScaleOutcome.Failed, stored.ErrorCode, started);
            }

            var now = _timeProvider.GetUtcNow();
            if (now >= deadline)
            {
                return Complete(deviceId, requestId, TareScaleOutcome.NoResponse, errorCode: null, started);
            }

            var remaining = deadline - now;
            var delay = remaining < _options.PollInterval ? remaining : _options.PollInterval;
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private TareScaleResult NotSent(string deviceId, Presence presence, DateTimeOffset started)
    {
        var reason = presence == Presence.Unknown
            ? "Device is unknown. With clean MQTT sessions a device that is not connected would never receive the command."
            : "Device is offline. With clean MQTT sessions an offline device would never receive the command.";
        return new TareScaleResult(
            deviceId,
            RequestId: null,
            TareScaleOutcome.NotSent,
            ErrorCode: null,
            ElapsedSeconds(started),
            reason);
    }

    private TareScaleResult Complete(
        string deviceId,
        string requestId,
        TareScaleOutcome outcome,
        string? errorCode,
        DateTimeOffset started) =>
        new(
            deviceId,
            requestId,
            outcome,
            errorCode,
            ElapsedSeconds(started),
            Reason: null);

    private double ElapsedSeconds(DateTimeOffset started)
    {
        var elapsed = _timeProvider.GetUtcNow() - started;
        return elapsed < TimeSpan.Zero ? 0 : elapsed.TotalSeconds;
    }
}
