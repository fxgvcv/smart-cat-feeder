using System.Text.Json;
using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;
using Feeder.Mcp;
using Feeder.Mcp.Tools;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace Feeder.Mcp.Tests;

public sealed class GetDeviceStatusToolTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Online_device_returns_online_structured_status()
    {
        var harness = new Harness();
        var lastSeen = Now.AddSeconds(-30);
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(lastSeen, firmware: "0.1.0"));

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.NotEqual(true, call.IsError);
        Assert.Equal(DeviceId, result.DeviceId);
        Assert.Equal("online", result.Presence);
        Assert.Null(result.Reason);
        Assert.Equal("2026-12-21T11:59:30.0000000Z", result.LastSeenAt);
        Assert.Equal(30, result.SecondsSinceLastSeen);
        Assert.Equal("0.1.0", result.Firmware);
        Assert.False(result.IsSimulator);
        Assert.Equal(-61, result.RssiDbm);
        Assert.Equal(3600, result.UptimeSeconds);
        Assert.Equal(600, result.OfflineAfterSeconds);
        Assert.Equal("feeder-01 is online.", Text(call));
    }

    [Fact]
    public async Task Last_Will_is_offline_with_reason_last_will()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(LastWill(Now.AddSeconds(-10)));

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.Equal("offline", result.Presence);
        Assert.Equal("last_will", result.Reason);
        Assert.Equal(10, result.SecondsSinceLastSeen);
        Assert.Null(result.Firmware);
        Assert.False(result.IsSimulator);
        Assert.Null(result.RssiDbm);
        Assert.Null(result.UptimeSeconds);
        Assert.Equal("feeder-01 is offline: Last Will.", Text(call));
    }

    [Fact]
    public async Task Silence_for_600_seconds_is_offline_with_reason_silent()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(Now.AddSeconds(-600), firmware: "0.1.0"));

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.Equal("offline", result.Presence);
        Assert.Equal("silent", result.Reason);
        Assert.Equal(600, result.SecondsSinceLastSeen);
        Assert.Equal(
            "feeder-01 is offline: no status message within the configured offline window (offline_after_seconds, 600 by default).",
            Text(call));
        Assert.Equal(600, result.OfflineAfterSeconds);
    }

    [Fact]
    public async Task Never_seen_device_is_unknown_and_not_an_error()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns((DeviceStatus?)null);

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.NotEqual(true, call.IsError);
        Assert.Equal("unknown", result.Presence);
        Assert.Equal("never_seen", result.Reason);
        Assert.Null(result.LastSeenAt);
        Assert.Null(result.SecondsSinceLastSeen);
        Assert.Null(result.Firmware);
        Assert.False(result.IsSimulator);
        Assert.Equal("feeder-01 is unknown: never seen.", Text(call));
    }

    [Fact]
    public async Task Invalid_device_id_is_a_tool_error()
    {
        var harness = new Harness();

        var error = await Assert.ThrowsAsync<McpException>(
            () => harness.CallAsync("feeder-1"));

        Assert.Contains("feeder-NN", error.Message, StringComparison.Ordinal);
        await harness.Statuses.DidNotReceive()
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Omitted_device_id_uses_the_configured_default()
    {
        var harness = new Harness(defaultDeviceId: "feeder-02");
        harness.Statuses.GetAsync("feeder-02", Arg.Any<CancellationToken>())
            .Returns(Online(Now.AddSeconds(-5), firmware: "0.1.0", deviceId: "feeder-02"));

        var call = await harness.CallAsync(deviceId: null);
        var result = Read(call);

        Assert.Equal("feeder-02", result.DeviceId);
        Assert.Equal("online", result.Presence);
        await harness.Statuses.Received(1).GetAsync("feeder-02", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Firmware_with_plus_sim_sets_is_simulator()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(Now.AddSeconds(-5), firmware: "0.1.0+sim"));

        var result = Read(await harness.CallAsync());

        Assert.True(result.IsSimulator);
        Assert.Equal("0.1.0+sim", result.Firmware);
        Assert.Equal("online", result.Presence);
    }

    [Fact]
    public async Task Last_Will_after_crash_keeps_is_simulator_when_firmware_is_retained()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(LastWill(Now.AddSeconds(-8), firmware: "0.1.0+sim"));

        var result = Read(await harness.CallAsync());

        Assert.Equal("offline", result.Presence);
        Assert.Equal("last_will", result.Reason);
        Assert.Equal("0.1.0+sim", result.Firmware);
        Assert.True(result.IsSimulator);
        Assert.Equal(-61, result.RssiDbm);
        Assert.Equal(3600, result.UptimeSeconds);
    }

    private static DeviceStatus Online(
        DateTimeOffset lastSeenAt,
        string firmware,
        string deviceId = DeviceId) =>
        new(
            deviceId,
            lastSeenAt,
            IsLastWill: false,
            Firmware: firmware,
            UptimeSeconds: 3600,
            Rssi: -61,
            CalibrationFactor: -7050.0m,
            LastTareAt: lastSeenAt.AddHours(-1),
            TimeSynced: true,
            DeviceTimestamp: lastSeenAt);

    private static DeviceStatus LastWill(
        DateTimeOffset lastSeenAt,
        string? firmware = null) =>
        new(
            DeviceId,
            lastSeenAt,
            IsLastWill: true,
            Firmware: firmware,
            UptimeSeconds: firmware is null ? null : 3600,
            Rssi: firmware is null ? null : -61,
            CalibrationFactor: firmware is null ? null : -7050.0m,
            LastTareAt: firmware is null ? null : lastSeenAt.AddHours(-1),
            TimeSynced: firmware is null ? null : true,
            DeviceTimestamp: firmware is null ? null : lastSeenAt);

    private static DeviceStatusResult Read(CallToolResult call)
    {
        Assert.NotNull(call.StructuredContent);
        return call.StructuredContent.Value.Deserialize<DeviceStatusResult>()
            ?? throw new InvalidOperationException("Structured content was empty.");
    }

    private static string Text(CallToolResult call) =>
        Assert.IsType<TextContentBlock>(Assert.Single(call.Content)).Text;

    private sealed class Harness
    {
        public Harness(string defaultDeviceId = DeviceId)
        {
            Clock = new FakeTimeProvider(Now);
            var presence = new GetDevicePresence(Statuses, Clock);
            Tools = new DeviceStatusTools(
                presence,
                Clock,
                new McpOptions { DefaultDeviceId = defaultDeviceId },
                new PresenceThresholds());
        }

        public IDeviceStatusRepository Statuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public FakeTimeProvider Clock { get; }

        public DeviceStatusTools Tools { get; }

        public Task<CallToolResult> CallAsync(string? deviceId = DeviceId) =>
            Tools.GetDeviceStatus(deviceId, TestContext.Current.CancellationToken);
    }
}
