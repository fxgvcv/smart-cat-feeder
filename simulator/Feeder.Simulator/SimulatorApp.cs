using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;
using Feeder.Simulator.Simulation;

namespace Feeder.Simulator;

/// <summary>
/// CLI entry orchestration. Extracted from <c>Program</c> so paths are unit-testable.
/// </summary>
public static class SimulatorApp
{
    public static async Task<int> RunAsync(
        string[] args,
        TimeProvider? timeProvider = null,
        Func<string, string, int, IMqttDeviceClient>? mqttFactory = null,
        TextWriter? output = null,
        TextWriter? error = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        output ??= Console.Out;
        error ??= Console.Error;
        timeProvider ??= TimeProvider.System;
        mqttFactory ??= static (deviceId, host, port) => new MqttDeviceClient(deviceId, host, port);

        CliOptions options;
        try
        {
            options = CliOptions.Parse(args);
        }
        catch (CliUsageException ex)
        {
            await error.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 2;
        }

        ScenarioDefinition scenario;
        try
        {
            scenario = ScenarioCatalog.Get(options.Scenario);
        }
        catch (CliUsageException ex)
        {
            await error.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 2;
        }

        var bootAt = timeProvider.GetUtcNow() + TimeSpan.FromSeconds(options.ClockOffsetSeconds);
        var emulator = new DeviceEmulator(bootAt, TimeSpan.FromSeconds(options.HeartbeatSeconds));
        var sensor = new SensorModel(options.Noise);
        await using var mqtt = mqttFactory(options.DeviceId, options.Host, options.Port);
        var engine = new SimulatorEngine(
            scenario,
            emulator,
            sensor,
            mqtt,
            timeProvider,
            TimeSpan.FromSeconds(options.ClockOffsetSeconds),
            options.Speed,
            options.CrashAfterSeconds is { } crash ? TimeSpan.FromSeconds(crash) : null,
            options.FreezeAfterSeconds is { } freeze ? TimeSpan.FromSeconds(freeze) : null,
            output);

        var failureMode = options.CrashAfterSeconds is { } crashSeconds
            ? $", crash-after={crashSeconds}s"
            : options.FreezeAfterSeconds is { } freezeSeconds
                ? $", freeze-after={freezeSeconds}s"
                : string.Empty;

        await output.WriteLineAsync(
            $"Starting scenario '{scenario.Name}' as {options.DeviceId} → {options.Host}:{options.Port} " +
            $"(speed={options.Speed}, heartbeat={options.HeartbeatSeconds}s, clock-offset={options.ClockOffsetSeconds}s{failureMode})")
            .ConfigureAwait(false);
        await output.WriteLineAsync(
            "Timestamps use the real clock (+ optional offset). Speed shortens wall waits only; " +
            "scale Detection__WindowSeconds for accelerated demos — do not fake time.")
            .ConfigureAwait(false);

        try
        {
            await engine.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Simulator failed: {ex.Message}").ConfigureAwait(false);
            return 1;
        }

        return 0;
    }
}
