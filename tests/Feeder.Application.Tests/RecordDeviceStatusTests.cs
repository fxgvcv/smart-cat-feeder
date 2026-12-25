using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class RecordDeviceStatusTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Newer_status_is_stored()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(T0));

        var newer = Online(T0.AddMinutes(5));
        await harness.ExecuteAsync(newer, T0.AddMinutes(5));

        harness.Statuses.Received(1).Upsert(Arg.Is<DeviceStatus>(s =>
            s.DeviceId == DeviceId
            && s.LastSeenAt == T0.AddMinutes(5)
            && s.Firmware == "0.1.1"
            && !s.IsLastWill));
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Older_or_equal_status_is_ignored()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(T0));

        await harness.ExecuteAsync(Online(T0.AddMinutes(-1), firmware: "0.0.9"), T0.AddMinutes(-1));
        await harness.ExecuteAsync(Online(T0, firmware: "0.0.9"), T0);

        harness.Statuses.DidNotReceive().Upsert(Arg.Any<DeviceStatus>());
        await harness.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Last_Will_is_stored()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(T0));

        var lastWill = new DeviceStatus(
            DeviceId,
            T0.AddSeconds(1),
            IsLastWill: true,
            Firmware: null,
            UptimeSeconds: null,
            Rssi: null,
            CalibrationFactor: null,
            LastTareAt: null,
            TimeSynced: null,
            DeviceTimestamp: null);

        await harness.ExecuteAsync(lastWill, T0.AddSeconds(1));

        harness.Statuses.Received(1).Upsert(Arg.Is<DeviceStatus>(s =>
            s.IsLastWill
            && s.LastSeenAt == T0.AddSeconds(1)
            && s.Firmware == "0.1.1"
            && s.UptimeSeconds == 120
            && s.Rssi == -55
            && s.CalibrationFactor == -7050.0m
            && s.LastTareAt == T0.AddHours(-1)
            && s.TimeSynced == true
            && s.DeviceTimestamp == T0));
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Last_Will_after_a_normal_status_keeps_the_firmware()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(Online(T0, firmware: "0.1.0+sim"));

        var lastWill = LastWill(T0.AddSeconds(1));
        await harness.ExecuteAsync(lastWill, T0.AddSeconds(1));

        harness.Statuses.Received(1).Upsert(Arg.Is<DeviceStatus>(s =>
            s.IsLastWill
            && s.LastSeenAt == T0.AddSeconds(1)
            && s.Firmware == "0.1.0+sim"
            && s.UptimeSeconds == 120
            && s.Rssi == -55));
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Last_Will_for_a_never_seen_device_stores_only_the_Last_Will()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns((DeviceStatus?)null);

        var lastWill = LastWill(T0);
        await harness.ExecuteAsync(lastWill, T0);

        harness.Statuses.Received(1).Upsert(Arg.Is<DeviceStatus>(s =>
            s.IsLastWill
            && s.LastSeenAt == T0
            && s.Firmware == null
            && s.UptimeSeconds == null
            && s.Rssi == null
            && s.CalibrationFactor == null
            && s.LastTareAt == null
            && s.TimeSynced == null
            && s.DeviceTimestamp == null));
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task First_status_for_a_device_is_stored()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns((DeviceStatus?)null);

        await harness.ExecuteAsync(Online(T0), T0);

        harness.Statuses.Received(1).Upsert(Arg.Any<DeviceStatus>());
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static DeviceStatus Online(DateTimeOffset lastSeenAt, string firmware = "0.1.1") =>
        new(
            DeviceId,
            lastSeenAt,
            IsLastWill: false,
            Firmware: firmware,
            UptimeSeconds: 120,
            Rssi: -55,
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
            UseCase = new RecordDeviceStatus(Statuses, UnitOfWork);
        }

        public IDeviceStatusRepository Statuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public RecordDeviceStatus UseCase { get; }

        public Task ExecuteAsync(DeviceStatus status, DateTimeOffset enqueuedAt) =>
            UseCase.ExecuteAsync(DeviceId, status, enqueuedAt, TestContext.Current.CancellationToken);
    }
}
