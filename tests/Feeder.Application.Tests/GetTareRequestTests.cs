using Feeder.Application.Abstractions;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using NSubstitute;

namespace Feeder.Application.Tests;

public sealed class GetTareRequestTests
{
    [Fact]
    public async Task Returns_the_stored_request()
    {
        var stored = new TareRequest(
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            "feeder-01",
            DateTimeOffset.UnixEpoch);
        var repository = Substitute.For<ITareRequestRepository>();
        repository.GetAsync(stored.RequestId, Arg.Any<CancellationToken>()).Returns(stored);
        var query = new GetTareRequest(repository);

        var result = await query.ExecuteAsync(stored.RequestId, TestContext.Current.CancellationToken);

        Assert.Same(stored, result);
    }
}
