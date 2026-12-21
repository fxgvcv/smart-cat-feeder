using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Simulation;

/// <summary>
/// Drives scenario sampling with a real <see cref="TimeProvider"/>. Never invents timestamps.
/// Speed only shortens wall waits and raises sample rate (N samples per wall second at --speed N).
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
    private readonly TextWriter _output;

    public SimulatorEngine(
        ScenarioDefinition scenario,
        DeviceEmulator emulator,
        SensorModel sensor,
        IMqttDeviceClient mqtt,
        TimeProvider timeProvider,
        TimeSpan clockOffset,
        int speed,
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

        _scenario = scenario;
        _emulator = emulator;
        _sensor = sensor;
        _mqtt = mqtt;
        _timeProvider = timeProvider;
        _clockOffset = clockOffset;
        _speed = speed;
        _output = output ?? TextWriter.Null;
    }

    public IReadOnlyList<TelemetryPayload> PublishedTelemetry { get; private set; } = [];

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await _mqtt.ConnectAsync(cancellationToken).ConfigureAwait(false);

        var bootTs = Now();
        var connectStatus = _emulator.CreateConnectStatus(bootTs);
        await _mqtt.PublishStatusAsync(connectStatus, cancellationToken).ConfigureAwait(false);
        WriteStatus(connectStatus);

        var published = new List<TelemetryPayload>();
        var sampleInterval = TimeSpan.FromSeconds(1.0 / _speed);
        var nextSampleAt = _timeProvider.GetUtcNow();

        for (var scenarioSecond = 0; scenarioSecond < _scenario.DurationSeconds; scenarioSecond++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var delay = nextSampleAt - _timeProvider.GetUtcNow();
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }

            nextSampleAt += sampleInterval;

            var segment = _scenario.SegmentAt(scenarioSecond);
            var measured = _sensor.Measure(segment, scenarioSecond);
            var decision = _emulator.ProcessSample(Now(), measured.Grams);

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

        PublishedTelemetry = published;
        _output.WriteLine();
        _output.WriteLine($"Scenario '{_scenario.Name}' finished.");
        _output.WriteLine(_scenario.ExpectedCloudOutcome);
    }

    private DateTimeOffset Now() => _timeProvider.GetUtcNow() + _clockOffset;

    private void WriteTelemetry(TelemetryPayload payload) =>
        _output.WriteLine($"telemetry {payload.ToContractJson()}");

    private void WriteStatus(StatusPayload payload) =>
        _output.WriteLine($"status    {payload.ToContractJson()}");
}
