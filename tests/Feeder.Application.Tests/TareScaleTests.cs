using Feeder.Application.Abstractions;
using Feeder.Application.Commands;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class TareScaleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Offline_device_does_not_call_the_Commands_Function()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync("feeder-01", Arg.Any<CancellationToken>())
            .Returns(new DeviceStatus(
                "feeder-01",
                Now.AddSeconds(-10),
                IsLastWill: true,
                Firmware: null,
                UptimeSeconds: null,
                Rssi: null,
                CalibrationFactor: null,
                LastTareAt: null,
                TimeSynced: null,
                DeviceTimestamp: null));

        var result = await harness.UseCase.ExecuteAsync(
            "feeder-01",
            TestContext.Current.CancellationToken);

        Assert.Equal(TareScaleOutcome.NotSent, result.Outcome);
        await harness.Commands.DidNotReceive()
            .RequestTareAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Online_device_polls_until_succeeded()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.Commands.RequestTareAsync("feeder-01", Arg.Any<CancellationToken>())
            .Returns("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        harness.Requests.GetAsync("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", Arg.Any<CancellationToken>())
            .Returns(
                new TareRequest("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", "feeder-01", Now),
                new TareRequest(
                    "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
                    "feeder-01",
                    Now,
                    TareRequestStatus.Succeeded,
                    Now.AddSeconds(1)));

        var execute = harness.UseCase.ExecuteAsync(
            "feeder-01",
            TestContext.Current.CancellationToken);
        for (var i = 0; i < 20 && !execute.IsCompleted; i++)
        {
            for (var spin = 0; spin < 50 && !execute.IsCompleted; spin++)
            {
                await Task.Yield();
            }

            if (!execute.IsCompleted)
            {
                harness.Clock.Advance(TimeSpan.FromMilliseconds(500));
            }
        }

        var result = await execute.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(TareScaleOutcome.Succeeded, result.Outcome);
        Assert.Equal(0.5, result.ElapsedSeconds);
    }

    [Fact]
    public void WaitSeconds_must_be_positive()
    {
        var harness = new Harness();
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => new TareScale(
                new GetDevicePresence(harness.Statuses, harness.Clock),
                new GetTareRequest(harness.Requests),
                harness.Commands,
                harness.Clock,
                new TareScaleOptions { WaitSeconds = 0 }));
        Assert.Contains("WaitSeconds", error.Message, StringComparison.Ordinal);
    }

    private sealed class Harness
    {
        public Harness()
        {
            Clock = new FakeTimeProvider(Now);
            UseCase = new TareScale(
                new GetDevicePresence(Statuses, Clock),
                new GetTareRequest(Requests),
                Commands,
                Clock);
        }

        public IDeviceStatusRepository Statuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public ITareRequestRepository Requests { get; } = Substitute.For<ITareRequestRepository>();

        public ICommandsTareClient Commands { get; } = Substitute.For<ICommandsTareClient>();

        public FakeTimeProvider Clock { get; }

        public TareScale UseCase { get; }

        public void SetOnline() =>
            Statuses.GetAsync("feeder-01", Arg.Any<CancellationToken>())
                .Returns(new DeviceStatus(
                    "feeder-01",
                    Now.AddSeconds(-5),
                    IsLastWill: false,
                    Firmware: "0.1.0",
                    UptimeSeconds: 10,
                    Rssi: -60,
                    CalibrationFactor: -7050.0m,
                    LastTareAt: Now.AddHours(-1),
                    TimeSynced: true,
                    DeviceTimestamp: Now.AddSeconds(-5)));
    }
}
