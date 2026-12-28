using Feeder.Domain.Entities;

namespace Feeder.Domain.Tests;

public sealed class TareRequestTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_000_000);

    [Fact]
    public void Completing_a_pending_request_succeeds()
    {
        var request = new TareRequest("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", "feeder-01", T0);

        request.CompleteSucceeded(T0.AddSeconds(2));

        Assert.Equal(TareRequestStatus.Succeeded, request.Status);
        Assert.Equal(T0.AddSeconds(2), request.CompletedAt);
        Assert.Null(request.ErrorCode);
    }

    [Fact]
    public void Completing_a_request_that_is_not_pending_does_nothing()
    {
        var request = new TareRequest("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", "feeder-01", T0);
        request.CompleteSucceeded(T0.AddSeconds(2));

        request.CompleteFailed(T0.AddSeconds(9), "HX711_NOT_READY");
        request.CompleteSucceeded(T0.AddSeconds(10));

        Assert.Equal(TareRequestStatus.Succeeded, request.Status);
        Assert.Equal(T0.AddSeconds(2), request.CompletedAt);
        Assert.Null(request.ErrorCode);
    }

    [Fact]
    public void RequestId_longer_than_36_characters_is_rejected()
    {
        var tooLong = new string('a', 37);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => new TareRequest(tooLong, "feeder-01", T0));
        Assert.Equal("requestId", ex.ParamName);
    }
}
