using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class GetDevicePresenceTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Never_seen_device_is_Unknown_NeverSeen()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns((DeviceStatus?)null);

        var result = await harness.ExecuteAsync();

        Assert.Equal(Presence.Unknown, result.Presence);
        Assert.Equal(PresenceReason.NeverSeen, result.Reason);
        Assert.Null(result.LastSeenAt);
        Assert.Null(result.Firmware);
    }

    [Fact]
    public async Task Last_Will_is_Offline_LastWill()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(LastWill(Now.AddSeconds(-10)));

        var result = await harness.ExecuteAsync();

        Assert.Equal(Presence.Offline, result.Presence);
        Assert.Equal(PresenceReason.LastWill, result.Reason);
        Assert.Equal(Now.AddSeconds(-10), result.LastSeenAt);
        Assert.True(result.IsLastWill);
        Assert.Null(result.Firmware);
    }

    [Fact]
    public async Task Recent_status_is_Online_with_informative_fields()
    {
        var harness = new Harness();
        var status = Online(Now.AddSeconds(-30));
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(status);

        var result = await harness.ExecuteAsync();

        Assert.Equal(Presence.Online, result.Presence);
        Assert.Null(result.Reason);
        Assert.Equal(status.LastSeenAt, result.LastSeenAt);
        Assert.Equal("0.1.0", result.Firmware);
        Assert.Equal(3600, result.UptimeSeconds);
        Assert.Equal(-61, result.Rssi);
        Assert.Equal(-7050.0m, result.CalibrationFactor);
        Assert.Equal(status.LastTareAt, result.LastTareAt);
        Assert.True(result.TimeSynced);
        Assert.Equal(status.DeviceTimestamp, result.DeviceTimestamp);
        Assert.False(result.IsLastWill);
    }

    [Fact]
    public async Task Silent_for_599_seconds_is_Online()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(Now.AddSeconds(-599)));

        var result = await harness.ExecuteAsync();

        Assert.Equal(Presence.Online, result.Presence);
        Assert.Null(result.Reason);
    }

    [Fact]
    public async Task Silent_for_600_seconds_is_Offline_Silent()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(Now.AddSeconds(-600)));

        var result = await harness.ExecuteAsync();

        Assert.Equal(Presence.Offline, result.Presence);
        Assert.Equal(PresenceReason.Silent, result.Reason);
        Assert.Equal(Now.AddSeconds(-600), result.LastSeenAt);
        Assert.Equal("0.1.0", result.Firmware);
    }

    private static DeviceStatus Online(DateTimeOffset lastSeenAt) =>
        new(
            DeviceId,
            lastSeenAt,
            IsLastWill: false,
            Firmware: "0.1.0",
            UptimeSeconds: 3600,
            Rssi: -61,
            CalibrationFactor: -7050.0m,
            LastTareAt: lastSeenAt.AddHours(-1),
            TimeSynced: true,
            DeviceTimestamp: lastSeenAt);

    private static DeviceStatus LastWill(DateTimeOffset lastSeenAt) =>
        new(
            DeviceId,
            lastSeenAt,
            IsLastWill: true,
            Firmware: null,
            UptimeSeconds: null,
            Rssi: null,
            CalibrationFactor: null,
            LastTareAt: null,
            TimeSynced: null,
            DeviceTimestamp: null);

    private sealed class Harness
    {
        public Harness()
        {
            Clock = new FakeTimeProvider(Now);
            UseCase = new GetDevicePresence(Statuses, Clock);
        }

        public IDeviceStatusRepository Statuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public FakeTimeProvider Clock { get; }

        public GetDevicePresence UseCase { get; }

        public Task<DevicePresenceResult> ExecuteAsync() =>
            UseCase.ExecuteAsync(DeviceId, TestContext.Current.CancellationToken);
    }
}
