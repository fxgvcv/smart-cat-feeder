using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Feeder.Infrastructure.Tests;

public sealed class PresenceThresholdsConfigurationTests
{
    [Fact]
    public void Bind_reads_Presence_OfflineAfterSeconds_from_configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Presence:OfflineAfterSeconds"] = "30"
            })
            .Build();

        var thresholds = PresenceThresholdsConfiguration.Bind(configuration);
        Assert.Equal(30, thresholds.OfflineAfterSeconds);
        Assert.False(PresenceThresholdsBinding.IsDefault(thresholds));
    }

    [Fact]
    public void Bind_returns_defaults_when_section_is_missing()
    {
        var configuration = new ConfigurationBuilder().Build();
        var thresholds = PresenceThresholdsConfiguration.Bind(configuration);
        Assert.True(PresenceThresholdsBinding.IsDefault(thresholds));
        Assert.Equal(600, thresholds.OfflineAfterSeconds);
    }

    [Fact]
    public async Task Warning_service_logs_when_thresholds_are_non_default()
    {
        var logger = Substitute.For<ILogger<PresenceThresholdsWarningService>>();
        var service = new PresenceThresholdsWarningService(
            new PresenceThresholds { OfflineAfterSeconds = 30 },
            logger);

        await service.StartAsync(TestContext.Current.CancellationToken);

        logger.Received().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(state => state.ToString()!.Contains("OfflineAfterSeconds=30", StringComparison.Ordinal)),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task Warning_service_does_not_log_for_defaults()
    {
        var logger = Substitute.For<ILogger<PresenceThresholdsWarningService>>();
        var service = new PresenceThresholdsWarningService(new PresenceThresholds(), logger);

        await service.StartAsync(TestContext.Current.CancellationToken);

        logger.DidNotReceive().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }
}
