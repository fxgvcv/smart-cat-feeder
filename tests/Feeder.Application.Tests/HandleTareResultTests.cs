using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class HandleTareResultTests
{
    private const string DeviceId = "feeder-01";
    private const string RequestId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);

    [Fact]
    public async Task Unknown_request_is_ignored()
    {
        var harness = new Harness();
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns((TareRequest?)null);

        var outcome = await harness.ExecuteAsync(ok: true);

        Assert.Equal(HandleTareResultOutcome.UnknownRequest, outcome);
        harness.Requests.DidNotReceive().Update(Arg.Any<TareRequest>());
        await harness.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Device_mismatch_is_ignored()
    {
        var harness = new Harness();
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Pending());

        var outcome = await harness.Sut.ExecuteAsync(
            "feeder-02",
            RequestId,
            ok: true,
            T0.AddSeconds(2),
            error: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(HandleTareResultOutcome.DeviceMismatch, outcome);
        harness.Requests.DidNotReceive().Update(Arg.Any<TareRequest>());
    }

    [Fact]
    public async Task Already_completed_request_is_ignored()
    {
        var harness = new Harness();
        var stored = Pending();
        stored.CompleteSucceeded(T0.AddSeconds(1));
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>()).Returns(stored);

        var outcome = await harness.ExecuteAsync(ok: false, error: "HX711_NOT_READY");

        Assert.Equal(HandleTareResultOutcome.AlreadyCompleted, outcome);
        Assert.Equal(TareRequestStatus.Succeeded, stored.Status);
        harness.Requests.DidNotReceive().Update(Arg.Any<TareRequest>());
    }

    [Fact]
    public async Task Ok_result_marks_succeeded()
    {
        var harness = new Harness();
        var stored = Pending();
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>()).Returns(stored);

        var outcome = await harness.ExecuteAsync(ok: true);

        Assert.Equal(HandleTareResultOutcome.Applied, outcome);
        Assert.Equal(TareRequestStatus.Succeeded, stored.Status);
        harness.Requests.Received(1).Update(stored);
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failed_result_stores_the_error_code()
    {
        var harness = new Harness();
        var stored = Pending();
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>()).Returns(stored);

        var outcome = await harness.ExecuteAsync(ok: false, error: "HX711_NOT_READY");

        Assert.Equal(HandleTareResultOutcome.Applied, outcome);
        Assert.Equal(TareRequestStatus.Failed, stored.Status);
        Assert.Equal("HX711_NOT_READY", stored.ErrorCode);
    }

    [Fact]
    public async Task Failed_result_without_error_stores_UNKNOWN()
    {
        var harness = new Harness();
        var stored = Pending();
        harness.Requests.GetAsync(RequestId, Arg.Any<CancellationToken>()).Returns(stored);

        var outcome = await harness.ExecuteAsync(ok: false, error: null);

        Assert.Equal(HandleTareResultOutcome.Applied, outcome);
        Assert.Equal(TareRequestStatus.Failed, stored.Status);
        Assert.Equal("UNKNOWN", stored.ErrorCode);
    }

    private static TareRequest Pending() => new(RequestId, DeviceId, T0);

    private sealed class Harness
    {
        public Harness()
        {
            Sut = new HandleTareResult(Requests, UnitOfWork);
        }

        public ITareRequestRepository Requests { get; } = Substitute.For<ITareRequestRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public HandleTareResult Sut { get; }

        public Task<HandleTareResultOutcome> ExecuteAsync(bool ok, string? error = null) =>
            Sut.ExecuteAsync(
                DeviceId,
                RequestId,
                ok,
                T0.AddSeconds(2),
                error,
                TestContext.Current.CancellationToken);
    }
}
