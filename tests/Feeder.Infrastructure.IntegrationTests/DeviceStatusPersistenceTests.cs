using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Infrastructure.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class DeviceStatusPersistenceTests : IAsyncLifetime
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    private readonly SqlServerFixture _sql;

    public DeviceStatusPersistenceTests(SqlServerFixture sql)
    {
        _sql = sql;
    }

    public async ValueTask InitializeAsync() =>
        await _sql.ResetTablesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Upsert_round_trip_preserves_status_fields()
    {
        var lastTare = T0.AddHours(-2);
        var deviceTs = T0.AddSeconds(-1);
        var status = new DeviceStatus(
            DeviceId,
            T0,
            IsLastWill: false,
            Firmware: "0.1.0",
            UptimeSeconds: 3600,
            Rssi: -61,
            CalibrationFactor: -7050.0m,
            LastTareAt: lastTare,
            TimeSynced: true,
            DeviceTimestamp: deviceTs);

        await using (var harness = CreateHarness())
        {
            harness.DeviceStatuses.Upsert(status);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var loadedHarness = CreateHarness();
        var loaded = await loadedHarness.DeviceStatuses.GetAsync(
            DeviceId,
            TestContext.Current.CancellationToken);
        Assert.NotNull(loaded);
        Assert.Equal(DeviceId, loaded.DeviceId);
        Assert.Equal(T0, loaded.LastSeenAt);
        Assert.Equal(T0.Offset, loaded.LastSeenAt.Offset);
        Assert.False(loaded.IsLastWill);
        Assert.Equal("0.1.0", loaded.Firmware);
        Assert.Equal(3600, loaded.UptimeSeconds);
        Assert.Equal(-61, loaded.Rssi);
        Assert.Equal(-7050.0m, loaded.CalibrationFactor);
        Assert.Equal(lastTare, loaded.LastTareAt);
        Assert.True(loaded.TimeSynced);
        Assert.Equal(deviceTs, loaded.DeviceTimestamp);
    }

    [Fact]
    public async Task Last_Will_row_stores_null_informative_fields()
    {
        var status = new DeviceStatus(
            DeviceId,
            T0,
            IsLastWill: true,
            Firmware: null,
            UptimeSeconds: null,
            Rssi: null,
            CalibrationFactor: null,
            LastTareAt: null,
            TimeSynced: null,
            DeviceTimestamp: null);

        await using (var harness = CreateHarness())
        {
            harness.DeviceStatuses.Upsert(status);
            await harness.UnitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var db = _sql.CreateContext();
        var row = Assert.Single(await db.DeviceStatuses.ToListAsync(TestContext.Current.CancellationToken));
        Assert.True(row.IsLastWill);
        Assert.Null(row.Firmware);
        Assert.Null(row.UptimeSeconds);
        Assert.Null(row.Rssi);
        Assert.Null(row.CalibrationFactor);
        Assert.Null(row.LastTareAt);
        Assert.Null(row.TimeSynced);
        Assert.Null(row.DeviceTimestamp);
    }

    [Fact]
    public async Task Older_status_does_not_overwrite_newer_through_use_case()
    {
        var newer = new DeviceStatus(
            DeviceId,
            T0.AddMinutes(5),
            IsLastWill: false,
            Firmware: "0.2.0",
            UptimeSeconds: 100,
            Rssi: -50,
            CalibrationFactor: -7000.0m,
            LastTareAt: T0,
            TimeSynced: true,
            DeviceTimestamp: T0.AddMinutes(5));
        var older = new DeviceStatus(
            DeviceId,
            T0,
            IsLastWill: false,
            Firmware: "0.1.0",
            UptimeSeconds: 50,
            Rssi: -70,
            CalibrationFactor: -7050.0m,
            LastTareAt: T0.AddHours(-1),
            TimeSynced: false,
            DeviceTimestamp: T0);

        await RecordAsync(newer, T0.AddMinutes(5));
        await RecordAsync(older, T0);

        await using var harness = CreateHarness();
        var loaded = await harness.DeviceStatuses.GetAsync(DeviceId, TestContext.Current.CancellationToken);
        Assert.NotNull(loaded);
        Assert.Equal(T0.AddMinutes(5), loaded.LastSeenAt);
        Assert.Equal("0.2.0", loaded.Firmware);
        Assert.Equal(100, loaded.UptimeSeconds);
        Assert.Equal(-50, loaded.Rssi);

        await using var db = _sql.CreateContext();
        Assert.Equal(1, await db.DeviceStatuses.CountAsync(TestContext.Current.CancellationToken));
    }

    private PersistenceHarness CreateHarness() => new(_sql.CreateContext());

    private async Task RecordAsync(DeviceStatus status, DateTimeOffset enqueuedAt)
    {
        var services = new ServiceCollection();
        services.AddFeederInfrastructure(_sql.ConnectionString);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var useCase = new RecordDeviceStatus(
            scope.ServiceProvider.GetRequiredService<IDeviceStatusRepository>(),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        await useCase.ExecuteAsync(DeviceId, status, enqueuedAt, TestContext.Current.CancellationToken);
    }
}
