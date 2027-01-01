using Feeder.Infrastructure.Hosting;

namespace Feeder.Infrastructure.Tests;

public sealed class FeederTimeZoneTests
{
    [Fact]
    public void Missing_Feeder_TimeZone_defaults_to_America_Sao_Paulo()
    {
        var timeZone = FeederTimeZone.Resolve(null);
        Assert.Equal("America/Sao_Paulo", timeZone.Id);
    }
}
