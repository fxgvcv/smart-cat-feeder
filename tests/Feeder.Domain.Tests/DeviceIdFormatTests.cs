using Feeder.Domain.ValueObjects;

namespace Feeder.Domain.Tests;

public sealed class DeviceIdFormatTests
{
    [Fact]
    public void DeviceIdFormat_accepts_feeder_NN()
    {
        Assert.True(DeviceIdFormat.IsValid("feeder-01"));
        Assert.False(DeviceIdFormat.IsValid("feeder-1"));
    }
}
