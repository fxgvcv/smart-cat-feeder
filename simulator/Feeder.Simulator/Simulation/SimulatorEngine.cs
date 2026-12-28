using System.Text.Json;
using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Simulation;

/// <summary>
/// Drives scenario sampling with a real <see cref="TimeProvider"/>. Never invents timestamps.
/// Speed only shortens wall waits and raises sample rate (N samples per wall second at --speed N).
/// Optional crash/freeze modes use wall-clock seconds from connect.
/// </summary>
public sealed class SimulatorEngine
{
    private readonly ScenarioDefinition _scenario;
    private readonly DeviceEmulator _emulator;
    private readonly SensorModel _sensor;
    private readonly IMqttDeviceClient _mqtt;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _clockOffset;
    private readonly int _speed;
    private readonly TimeSpan? _crashAfter;
    private readonly TimeSpan? _freezeAfter;
    private readonly TextWriter _output;
    private decimal? _lastMeasuredGrams;

    public SimulatorEngine(
        ScenarioDefinition scenario,
        DeviceEmulator emulator,
        SensorModel sensor,
        IMqttDeviceClient mqtt,
        TimeProvider timeProvider,
        TimeSpan clockOffset,
        int speed,
        TimeSpan? crashAfter = null,
        TimeSpan? freezeAfter = null,
        TextWriter? output = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(emulator);
        ArgumentNullException.ThrowIfNull(sensor);
        ArgumentNullException.ThrowIfNull(mqtt);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (speed < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(speed));
        }

        if (crashAfter is { } crash && crash <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(crashAfter));
        }

        if (freezeAfter is { } freeze && freeze <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(freezeAfter));
        }

        if (crashAfter is not null && freezeAfter is not null)
        {
            throw new ArgumentException("Only one of crashAfter or freezeAfter may be set.");
        }

        _scenario = scenario;
        _emulator = emulator;
        _sensor = sensor;
        _mqtt = mqtt;
        _timeProvider = timeProvider;
        _clockOffset = clockOffset;
        _speed = speed;
        _crashAfter = crashAfter;
        _freezeAfter = freezeAfter;
        _output = output ?? TextWriter.Null;
    }

    public IReadOnlyList<TelemetryPayload> PublishedTelemetry { get; private set; } = [];

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await _mqtt.ConnectAsync(cancellationToken).ConfigureAwait(false);
        await _mqtt.SubscribeToTareCommandsAsync(cancellationToken).ConfigureAwait(false);
        var connectedAt = _timeProvider.GetUtcNow();

        var bootTs = Now();
        var connectStatus = _emulator.CreateConnectStatus(bootTs);
        await _mqtt.PublishStatusAsync(connectStatus, cancellationToken).ConfigureAwait(false);
        WriteStatus(connectStatus);

        var published = new List<TelemetryPayload>();
        var sampleInterval = TimeSpan.FromSeconds(1.0 / _speed);
        var nextSampleAt = _timeProvider.GetUtcNow();
        var frozen = false;
        var scenarioSecond = 0;
        var holdAfterScenario = _crashAfter is not null || _freezeAfter is not null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await HandlePendingTareCommandsAsync(cancellationToken).ConfigureAwait(false);

            var elapsed = _timeProvider.GetUtcNow() - connectedAt;
            if (_crashAfter is { } crashAfter && elapsed >= crashAfter)
            {
                await _mqtt.AbruptCloseAsync(cancellationToken).ConfigureAwait(false);
                _output.WriteLine(
                    $"Crash mode: dropped MQTT after {crashAfter.TotalSeconds:0}s without DISCONNECT (Last Will expected).");
                PublishedTelemetry = published;
                return;
            }

            if (!frozen && _freezeAfter is { } freezeAfter && elapsed >= freezeAfter)
            {
                frozen = true;
                _output.WriteLine(
                    $"Freeze mode: stopped telemetry/status after {freezeAfter.TotalSeconds:0}s; MQTT stay-alive continues.");
            }

            if (scenarioSecond >= _scenario.DurationSeconds)
            {
                if (!holdAfterScenario || (frozen && _crashAfter is null))
                {
                    // No failure mode, or already frozen: finish scenario (freeze keeps process alive below).
                    if (!holdAfterScenario)
                    {
                        break;
                    }

                    // Frozen: keep the session open until cancelled so keep-alive continues.
                    var delay = nextSampleAt - _timeProvider.GetUtcNow();
                    if (delay > TimeSpan.Zero)
                    {
                        await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
                    }

                    nextSampleAt += sampleInterval;
                    continue;
                }

                // Crash still pending: keep heartbeats with the last segment weight until crash fires.
            }

            var delayToSample = nextSampleAt - _timeProvider.GetUtcNow();
            if (delayToSample > TimeSpan.Zero)
            {
                await Task.Delay(delayToSample, _timeProvider, cancellationToken).ConfigureAwait(false);
            }

            nextSampleAt += sampleInterval;

            var sampleSecond = scenarioSecond < _scenario.DurationSeconds
                ? scenarioSecond
                : _scenario.DurationSeconds - 1;
            var segment = _scenario.SegmentAt(sampleSecond);
            var measured = _sensor.Measure(segment, sampleSecond);
            _lastMeasuredGrams = measured.Grams;
            var decision = _emulator.ProcessSample(Now(), measured.Grams);

            if (!frozen)
            {
                if (decision.Status is { } status)
                {
                    await _mqtt.PublishStatusAsync(status, cancellationToken).ConfigureAwait(false);
                    WriteStatus(status);
                }

                if (decision.Telemetry is { } telemetry)
                {
                    await _mqtt.PublishTelemetryAsync(telemetry, cancellationToken).ConfigureAwait(false);
                    published.Add(telemetry);
                    WriteTelemetry(telemetry);
                }
            }

            if (scenarioSecond < _scenario.DurationSeconds)
            {
                scenarioSecond++;
            }
        }

        PublishedTelemetry = published;
        _output.WriteLine();
        _output.WriteLine($"Scenario '{_scenario.Name}' finished.");
        _output.WriteLine(_scenario.ExpectedCloudOutcome);
    }

    private async Task HandlePendingTareCommandsAsync(CancellationToken cancellationToken)
    {
        while (_mqtt.TryDequeueTareCommand(out var payloadJson))
        {
            var now = Now();
            if (!TryReadRequestId(payloadJson, out var requestId))
            {
                await _mqtt.PublishTareResultAsync(
                    "invalid",
                    ok: false,
                    now.ToUnixTimeMilliseconds(),
                    "INVALID_COMMAND",
                    cancellationToken).ConfigureAwait(false);
                _output.WriteLine("tare      invalid command");
                continue;
            }

            var current = _lastMeasuredGrams ?? 0m;
            _sensor.Tare(current);
            _emulator.ApplyTare(now);
            _lastMeasuredGrams = 0m;
            await _mqtt.PublishTareResultAsync(
                requestId,
                ok: true,
                now.ToUnixTimeMilliseconds(),
                error: null,
                cancellationToken).ConfigureAwait(false);
            _output.WriteLine($"tare      ok request_id={requestId}");
        }
    }

    private static bool TryReadRequestId(string payloadJson, out string requestId)
    {
        requestId = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("request_id", out var element)
                || element.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var value = element.GetString();
            if (string.IsNullOrWhiteSpace(value) || value.Length > 36)
            {
                return false;
            }

            requestId = value;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private DateTimeOffset Now() => _timeProvider.GetUtcNow() + _clockOffset;

    private void WriteTelemetry(TelemetryPayload payload) =>
        _output.WriteLine($"telemetry {payload.ToContractJson()}");

    private void WriteStatus(StatusPayload payload) =>
        _output.WriteLine($"status    {payload.ToContractJson()}");
}
