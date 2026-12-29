using Feeder.Application.Abstractions;
using Feeder.Application.Commands;
using Feeder.Domain.Entities;
using Feeder.Functions.Commands;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Feeder.Functions.Commands.Tests;

public sealed class RequestDeviceTareTests
{
    [Fact]
    public async Task Valid_device_returns_202_with_request_id()
    {
        var publisher = Substitute.For<ITareCommandPublisher>();
        var requests = Substitute.For<ITareRequestRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var function = new RequestDeviceTare(
            new RequestTare(requests, publisher, unitOfWork, TimeProvider.System));

        var result = await function.Run(
            new DefaultHttpContext().Request,
            "feeder-01",
            TestContext.Current.CancellationToken);

        var accepted = Assert.IsType<AcceptedResult>(result);
        var body = Assert.IsType<Dictionary<string, string>>(accepted.Value);
        Assert.True(body.ContainsKey("request_id"));
        Assert.Equal(36, body["request_id"].Length);
        await publisher.Received(1).PublishAsync("feeder-01", body["request_id"], Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("feeder-1")]
    [InlineData("FEEDER-01")]
    [InlineData("scale-01")]
    [InlineData("")]
    public async Task Invalid_device_id_returns_400(string deviceId)
    {
        var function = new RequestDeviceTare(
            new RequestTare(
                Substitute.For<ITareRequestRepository>(),
                Substitute.For<ITareCommandPublisher>(),
                Substitute.For<IUnitOfWork>(),
                TimeProvider.System));

        var result = await function.Run(
            new DefaultHttpContext().Request,
            deviceId,
            TestContext.Current.CancellationToken);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void DeviceIdFormat_accepts_feeder_NN()
    {
        Assert.True(DeviceIdFormat.IsValid("feeder-01"));
        Assert.False(DeviceIdFormat.IsValid("feeder-1"));
    }
}
