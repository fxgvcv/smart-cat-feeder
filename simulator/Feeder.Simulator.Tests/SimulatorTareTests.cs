using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Feeder.Simulator.Scenarios;
using Feeder.Simulator.Simulation;
using Microsoft.Extensions.Time.Testing;

namespace Feeder.Simulator.Tests;

public sealed class SimulatorTareTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-12-21T15:00:00Z");

    [Fact]
    public async Task Valid_tare_command_zeros_the_next_samples_and_publishes_ok()
    {
        var time = new FakeTimeProvider(Start);
        var mqtt = new QueueingMqttClient();
        var scenario = new ScenarioDefinition(
            "idle",
            [new WeightSegment(0, 6, 300.0m)],
            "test");
        var engine = new SimulatorEngine(
            scenario,
            new DeviceEmulator(Start, TimeSpan.FromHours(1)),
            new SensorModel(noise: false),
            mqtt,
            time,
            TimeSpan.Zero,
            speed: 1);

        var run = engine.RunAsync(TestContext.Current.CancellationToken);
        await AdvanceUntilAsync(time, run, () => mqtt.Telemetry.Count >= 1);
        mqtt.Enqueue("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""");
        await FinishAsync(time, run, scenario.DurationSeconds);

        var result = Assert.Single(mqtt.TareResults);
        Assert.Equal("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", result.RequestId);
        Assert.True(result.Ok);
        Assert.Null(result.Error);
        Assert.Contains(mqtt.Telemetry, item => item.WeightG == 300.0m);
        Assert.Contains(
            mqtt.Telemetry,
            item => item.WeightG == 0.0m && item.LastTareTs == result.TsMs);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("""{"foo":1}""")]
    [InlineData("""{"request_id":""}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeeex"}""")]
    public async Task Invalid_tare_command_publishes_INVALID_COMMAND(string payload)
    {
        var time = new FakeTimeProvider(Start);
        var mqtt = new QueueingMqttClient();
        mqtt.Enqueue(payload);
        var scenario = new ScenarioDefinition(
            "idle",
            [new WeightSegment(0, 2, 300.0m)],
            "test");
        var engine = new SimulatorEngine(
            scenario,
            new DeviceEmulator(Start, TimeSpan.FromHours(1)),
            new SensorModel(noise: false),
            mqtt,
            time,
            TimeSpan.Zero,
            speed: 1);

        await RunWithFakeTimeAsync(time, engine, scenario.DurationSeconds);

        var result = Assert.Single(mqtt.TareResults);
        Assert.Equal("invalid", result.RequestId);
        Assert.False(result.Ok);
        Assert.Equal("INVALID_COMMAND", result.Error);
        Assert.All(mqtt.Telemetry, item => Assert.Equal(300.0m, item.WeightG));
    }

    private static async Task AdvanceUntilAsync(FakeTimeProvider time, Task run, Func<bool> done)
    {
        for (var i = 0; i < 40 && !run.IsCompleted && !done(); i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }

        Assert.True(done() || run.IsCompleted, "Simulator did not publish the first sample.");
    }

    private static async Task FinishAsync(FakeTimeProvider time, Task run, int scenarioSeconds)
    {
        for (var i = 0; i < scenarioSeconds + 50 && !run.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }

        Assert.True(run.IsCompleted, "Simulator run did not finish after advancing FakeTimeProvider.");
        await run;
    }

    private static async Task RunWithFakeTimeAsync(FakeTimeProvider time, SimulatorEngine engine, int scenarioSeconds)
    {
        var run = engine.RunAsync(TestContext.Current.CancellationToken);
        await FinishAsync(time, run, scenarioSeconds);
    }

    private sealed class QueueingMqttClient : IMqttDeviceClient
    {
        private readonly Queue<string> _commands = new();

        public List<TelemetryPayload> Telemetry { get; } = [];

        public List<(string RequestId, bool Ok, long TsMs, string? Error)> TareResults { get; } = [];

        public bool IsConnected { get; private set; }

        public void Enqueue(string payloadJson) => _commands.Enqueue(payloadJson);

        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task PublishTelemetryAsync(TelemetryPayload payload, CancellationToken cancellationToken = default)
        {
            Telemetry.Add(payload);
            return Task.CompletedTask;
        }

        public Task PublishStatusAsync(StatusPayload payload, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SubscribeToTareCommandsAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public bool TryDequeueTareCommand(out string payloadJson) =>
            _commands.TryDequeue(out payloadJson!);

        public Task PublishTareResultAsync(
            string requestId,
            bool ok,
            long tsMs,
            string? error,
            CancellationToken cancellationToken = default)
        {
            TareResults.Add((requestId, ok, tsMs, error));
            return Task.CompletedTask;
        }

        public Task AbruptCloseAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = false;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            IsConnected = false;
            return ValueTask.CompletedTask;
        }
    }
}
