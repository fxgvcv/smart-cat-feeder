using Feeder.Domain.Entities;
using Feeder.Domain.Services;

namespace Feeder.Domain.Tests;

public sealed class DevicePresenceTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);
    private static readonly PresenceThresholds Thresholds = new();

    [Fact]
    public void No_status_is_Unknown_NeverSeen()
    {
        var result = DevicePresence.Evaluate(null, Now, Thresholds);

        Assert.Equal(Presence.Unknown, result.Presence);
        Assert.Equal(PresenceReason.NeverSeen, result.Reason);
    }

    [Fact]
    public void Last_Will_is_Offline_LastWill_even_when_recent()
    {
        var status = Status(Now.AddSeconds(-1), isLastWill: true);

        var result = DevicePresence.Evaluate(status, Now, Thresholds);

        Assert.Equal(Presence.Offline, result.Presence);
        Assert.Equal(PresenceReason.LastWill, result.Reason);
    }

    [Fact]
    public void Recent_status_is_Online()
    {
        var status = Status(Now.AddSeconds(-30), isLastWill: false);

        var result = DevicePresence.Evaluate(status, Now, Thresholds);

        Assert.Equal(Presence.Online, result.Presence);
        Assert.Null(result.Reason);
    }

    [Fact]
    public void Silent_for_599_seconds_is_still_Online()
    {
        var status = Status(Now.AddSeconds(-599), isLastWill: false);

        var result = DevicePresence.Evaluate(status, Now, Thresholds);

        Assert.Equal(Presence.Online, result.Presence);
        Assert.Null(result.Reason);
    }

    [Fact]
    public void Silent_for_600_seconds_is_Offline_Silent()
    {
        var status = Status(Now.AddSeconds(-600), isLastWill: false);

        var result = DevicePresence.Evaluate(status, Now, Thresholds);

        Assert.Equal(Presence.Offline, result.Presence);
        Assert.Equal(PresenceReason.Silent, result.Reason);
    }

    [Fact]
    public void Silent_beyond_threshold_is_Offline_Silent()
    {
        var status = Status(Now.AddSeconds(-(Thresholds.OfflineAfterSeconds + 1)), isLastWill: false);

        var result = DevicePresence.Evaluate(status, Now, Thresholds);

        Assert.Equal(Presence.Offline, result.Presence);
        Assert.Equal(PresenceReason.Silent, result.Reason);
    }

    private static DeviceStatus Status(DateTimeOffset lastSeenAt, bool isLastWill) =>
        new(
            DeviceId,
            lastSeenAt,
            isLastWill,
            Firmware: isLastWill ? null : "0.1.0",
            UptimeSeconds: isLastWill ? null : 60,
            Rssi: isLastWill ? null : -61,
            CalibrationFactor: isLastWill ? null : -7050.0m,
            LastTareAt: isLastWill ? null : lastSeenAt.AddHours(-1),
            TimeSynced: isLastWill ? null : true,
            DeviceTimestamp: isLastWill ? null : lastSeenAt);
}
