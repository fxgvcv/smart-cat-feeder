using Feeder.Simulator;
using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;
using Feeder.Simulator.Simulation;

return await RunAsync(args);

static async Task<int> RunAsync(string[] args)
{
    CliOptions options;
    try
    {
        options = CliOptions.Parse(args);
    }
    catch (CliUsageException ex)
    {
        await Console.Error.WriteLineAsync(ex.Message);
        return 2;
    }

    ScenarioDefinition scenario;
    try
    {
        scenario = ScenarioCatalog.Get(options.Scenario);
    }
    catch (CliUsageException ex)
    {
        await Console.Error.WriteLineAsync(ex.Message);
        return 2;
    }

    var timeProvider = TimeProvider.System;
    var bootAt = timeProvider.GetUtcNow() + TimeSpan.FromSeconds(options.ClockOffsetSeconds);
    var emulator = new DeviceEmulator(bootAt, TimeSpan.FromSeconds(options.HeartbeatSeconds));
    var sensor = new SensorModel(options.Noise);

    await using var mqtt = new MqttDeviceClient(options.DeviceId, options.Host, options.Port);
    var engine = new SimulatorEngine(
        scenario,
        emulator,
        sensor,
        mqtt,
        timeProvider,
        TimeSpan.FromSeconds(options.ClockOffsetSeconds),
        options.Speed,
        Console.Out);

    Console.WriteLine(
        $"Starting scenario '{scenario.Name}' as {options.DeviceId} → {options.Host}:{options.Port} " +
        $"(speed={options.Speed}, heartbeat={options.HeartbeatSeconds}s, clock-offset={options.ClockOffsetSeconds}s)");
    Console.WriteLine(
        "Timestamps use the real clock (+ optional offset). Speed shortens wall waits only; " +
        "scale Detection__WindowSeconds for accelerated demos — do not fake time.");

    try
    {
        await engine.RunAsync();
    }
    catch (Exception ex)
    {
        await Console.Error.WriteLineAsync($"Simulator failed: {ex.Message}");
        return 1;
    }

    return 0;
}
