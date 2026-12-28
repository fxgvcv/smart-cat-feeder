using Feeder.Application.Abstractions;
using Feeder.Application.Commands;
using Feeder.Domain.Entities;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class RequestTareTests
{
    private const string DeviceId = "feeder-01";
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse(
        "2026-12-28T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Creates_pending_request_then_publishes()
    {
        var harness = new Harness();

        var request = await harness.Sut.ExecuteAsync(DeviceId, TestContext.Current.CancellationToken);

        Assert.Equal(DeviceId, request.DeviceId);
        Assert.Equal(TareRequestStatus.Pending, request.Status);
        Assert.Equal(36, request.RequestId.Length);
        Assert.Equal(T0, request.RequestedAt);
        harness.Requests.Received(1).Add(Arg.Is<TareRequest>(r => r.Status == TareRequestStatus.Pending));
        await harness.Publisher.Received(1)
            .PublishAsync(DeviceId, request.RequestId, Arg.Any<CancellationToken>());
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_failure_marks_PUBLISH_FAILED_and_rethrows()
    {
        var harness = new Harness();
        harness.Publisher.PublishAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("broker down"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Sut.ExecuteAsync(DeviceId, TestContext.Current.CancellationToken));

        Assert.Equal("broker down", exception.Message);
        harness.Requests.Received(1).Update(Arg.Is<TareRequest>(r =>
            r.Status == TareRequestStatus.Failed
            && r.ErrorCode == TareRequest.PublishFailedErrorCode));
        await harness.UnitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private sealed class Harness
    {
        public Harness()
        {
            var time = new FakeTimeProvider(T0);
            Sut = new RequestTare(Requests, Publisher, UnitOfWork, time);
        }

        public ITareRequestRepository Requests { get; } = Substitute.For<ITareRequestRepository>();

        public ITareCommandPublisher Publisher { get; } = Substitute.For<ITareCommandPublisher>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public RequestTare Sut { get; }
    }
}
