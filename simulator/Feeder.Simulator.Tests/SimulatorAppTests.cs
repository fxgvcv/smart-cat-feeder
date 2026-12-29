using Feeder.Simulator.Device;
using Feeder.Simulator.Mqtt;
using Microsoft.Extensions.Time.Testing;

namespace Feeder.Simulator.Tests;

public sealed class SimulatorAppTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-12-21T18:00:00Z");

    [Fact]
    public async Task Run_returns_two_when_scenario_is_missing()
    {
        var error = new StringWriter();
        var code = await SimulatorApp.RunAsync(
            ["--device", "feeder-01"],
            error: error,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, code);
        Assert.Contains("--scenario", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_returns_two_when_scenario_is_unknown()
    {
        var error = new StringWriter();
        var code = await SimulatorApp.RunAsync(
            ["--scenario", "nope"],
            error: error,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, code);
        Assert.Contains("Unknown scenario", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_executes_a_short_scenario_with_injected_dependencies()
    {
        var time = new FakeTimeProvider(Start);
        var mqtt = new RecordingMqttClient();
        var output = new StringWriter();

        var run = SimulatorApp.RunAsync(
            ["--scenario", "refill", "--speed", "60", "--heartbeat-seconds", "3600"],
            timeProvider: time,
            mqttFactory: (_, _, _) => mqtt,
            output: output,
            cancellationToken: TestContext.Current.CancellationToken);

        for (var i = 0; i < 200 && !run.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            await Task.Yield();
        }

        Assert.Equal(0, await run);
        Assert.True(mqtt.Connected);
        Assert.NotEmpty(mqtt.Telemetry);
        Assert.Contains("refill", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_returns_one_when_mqtt_connect_fails()
    {
        var error = new StringWriter();
        var code = await SimulatorApp.RunAsync(
            ["--scenario", "idle", "--speed", "60", "--heartbeat-seconds", "5"],
            timeProvider: new FakeTimeProvider(Start),
            mqttFactory: (_, _, _) => new FailingMqttClient(),
            error: error,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, code);
        Assert.Contains("Simulator failed", error.ToString(), StringComparison.Ordinal);
    }

    private sealed class RecordingMqttClient : IMqttDeviceClient
    {
        public bool Connected { get; private set; }

        public List<TelemetryPayload> Telemetry { get; } = [];

        public bool IsConnected => Connected;

        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            Connected = true;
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

        public bool TryDequeueTareCommand(out string payloadJson)
        {
            payloadJson = string.Empty;
            return false;
        }

        public Task PublishTareResultAsync(
            string requestId,
            bool ok,
            long tsMs,
            string? error,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AbruptCloseAsync(CancellationToken cancellationToken = default)
        {
            Connected = false;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FailingMqttClient : IMqttDeviceClient
    {
        public bool IsConnected => false;

        public Task ConnectAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("broker down");

        public Task PublishTelemetryAsync(TelemetryPayload payload, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task PublishStatusAsync(StatusPayload payload, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SubscribeToTareCommandsAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public bool TryDequeueTareCommand(out string payloadJson)
        {
            payloadJson = string.Empty;
            return false;
        }

        public Task PublishTareResultAsync(
            string requestId,
            bool ok,
            long tsMs,
            string? error,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AbruptCloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
