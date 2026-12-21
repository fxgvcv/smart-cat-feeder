using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;
using Feeder.Simulator.Simulation;
using Microsoft.Extensions.Time.Testing;
using MQTTnet.Protocol;

namespace Feeder.Simulator.Tests;

public sealed class SimulatorEngineTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-12-21T15:00:00Z");

    [Fact]
    public async Task Meal_scenario_publishes_three_drops_totaling_twelve_grams()
    {
        var mqtt = await RunMealCaptureAsync(speed: 60, heartbeatHours: 1);

        // Gradual 1 g/s ramps publish every 3 g: 200 → 197 → 194 → 191 → 188.
        var stableWeights = mqtt.Where(item => item.Stable).Select(item => item.WeightG).ToArray();
        Assert.Equal([200.0m, 197.0m, 194.0m, 191.0m, 188.0m], stableWeights);
        Assert.Equal(12.0m, stableWeights[0] - stableWeights[^1]);
    }

    [Fact]
    public async Task Speed_sixty_publishes_same_weights_in_compressed_wall_time()
    {
        var slow = await RunMealCaptureAsync(speed: 1, heartbeatHours: 1);
        var fast = await RunMealCaptureAsync(speed: 60, heartbeatHours: 1);

        Assert.Equal(
            slow.Where(item => item.Stable).Select(item => item.WeightG).ToArray(),
            fast.Where(item => item.Stable).Select(item => item.WeightG).ToArray());

        var slowSpan = slow[^1].Ts - slow[0].Ts;
        var fastSpan = fast[^1].Ts - fast[0].Ts;
        Assert.True(fastSpan < slowSpan / 10, $"fast={fastSpan}ms slow={slowSpan}ms");
    }

    [Fact]
    public async Task Clock_offset_shifts_timestamps_only()
    {
        var offset = TimeSpan.FromSeconds(120);
        var time = new FakeTimeProvider(Start);
        var mqtt = new RecordingMqttClient();
        var scenario = new ScenarioDefinition(
            "short",
            [new WeightSegment(0, 3, 100.0m), new WeightSegment(3, 2, 110.0m)],
            "test");
        var emulator = new DeviceEmulator(Start + offset, TimeSpan.FromHours(1));
        var engine = new SimulatorEngine(
            scenario,
            emulator,
            new SensorModel(noise: false),
            mqtt,
            time,
            offset,
            speed: 1);

        await RunWithFakeTimeAsync(time, engine, scenario.DurationSeconds, speed: 1);

        // Abrupt 100→110 publishes unstable, then the stable-transition rule re-publishes 110 stable.
        Assert.Equal(3, mqtt.Telemetry.Count);
        Assert.Equal(100.0m, mqtt.Telemetry[0].WeightG);
        Assert.Equal(110.0m, mqtt.Telemetry[1].WeightG);
        Assert.Equal(110.0m, mqtt.Telemetry[2].WeightG);
        Assert.True(mqtt.Telemetry[0].Stable);
        Assert.False(mqtt.Telemetry[1].Stable);
        Assert.True(mqtt.Telemetry[2].Stable);
        Assert.Equal((Start + offset).ToUnixTimeMilliseconds(), mqtt.Telemetry[0].Ts);
        Assert.Equal(
            (Start + offset + TimeSpan.FromSeconds(3)).ToUnixTimeMilliseconds(),
            mqtt.Telemetry[1].Ts);
        Assert.Equal(
            (Start + offset + TimeSpan.FromSeconds(4)).ToUnixTimeMilliseconds(),
            mqtt.Telemetry[2].Ts);
    }

    [Fact]
    public void Mqtt_options_configure_retained_last_will_on_status()
    {
        var options = MqttDeviceClient.BuildOptions("feeder-01", "127.0.0.1", 1883);
        Assert.Equal("feeder-01", options.ClientId);
        Assert.Equal("feeder/feeder-01/status", options.WillTopic);
        Assert.True(options.WillRetain);
        Assert.Equal(MqttQualityOfServiceLevel.AtLeastOnce, options.WillQualityOfServiceLevel);
        Assert.Equal(
            """{"online":false}""",
            System.Text.Encoding.UTF8.GetString(options.WillPayload));
    }

    private static async Task<IReadOnlyList<TelemetryPayload>> RunMealCaptureAsync(int speed, int heartbeatHours)
    {
        var time = new FakeTimeProvider(Start);
        var mqtt = new RecordingMqttClient();
        var scenario = ScenarioCatalog.Meal();
        var emulator = new DeviceEmulator(Start, TimeSpan.FromHours(heartbeatHours));
        var engine = new SimulatorEngine(
            scenario,
            emulator,
            new SensorModel(noise: false),
            mqtt,
            time,
            TimeSpan.Zero,
            speed);

        await RunWithFakeTimeAsync(time, engine, scenario.DurationSeconds, speed);
        return mqtt.Telemetry;
    }

    private static async Task RunWithFakeTimeAsync(
        FakeTimeProvider time,
        SimulatorEngine engine,
        int scenarioSeconds,
        int speed)
    {
        var run = engine.RunAsync(TestContext.Current.CancellationToken);
        var sampleInterval = TimeSpan.FromSeconds(1.0 / speed);
        for (var i = 0; i < scenarioSeconds + 50 && !run.IsCompleted; i++)
        {
            time.Advance(sampleInterval);
            await Task.Yield();
        }

        Assert.True(run.IsCompleted, "Simulator run did not finish after advancing FakeTimeProvider.");
        await run;
    }

    private sealed class RecordingMqttClient : IMqttDeviceClient
    {
        public List<TelemetryPayload> Telemetry { get; } = [];

        public List<StatusPayload> Status { get; } = [];

        public Task ConnectAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task PublishTelemetryAsync(TelemetryPayload payload, CancellationToken cancellationToken = default)
        {
            Telemetry.Add(payload);
            return Task.CompletedTask;
        }

        public Task PublishStatusAsync(StatusPayload payload, CancellationToken cancellationToken = default)
        {
            Status.Add(payload);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
