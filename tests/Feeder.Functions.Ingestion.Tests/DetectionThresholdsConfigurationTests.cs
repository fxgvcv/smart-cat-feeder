using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class DetectionThresholdsConfigurationTests
{
    [Fact]
    public void Bind_reads_Detection_WindowSeconds_from_configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Detection:WindowSeconds"] = "5",
                ["Detection:MealMinDropGrams"] = "5",
                ["Detection:RefillMinIncreaseGrams"] = "5",
                ["Detection:NoiseGrams"] = "3"
            })
            .Build();

        var thresholds = DetectionThresholdsConfiguration.Bind(configuration);
        Assert.Equal(5, thresholds.WindowSeconds);
        Assert.Equal(5m, thresholds.MealMinDropGrams);
        Assert.False(DetectionThresholdsBinding.IsDefault(thresholds));
    }

    [Fact]
    public void Bind_returns_defaults_when_section_is_missing()
    {
        var configuration = new ConfigurationBuilder().Build();
        var thresholds = DetectionThresholdsConfiguration.Bind(configuration);
        Assert.True(DetectionThresholdsBinding.IsDefault(thresholds));
        Assert.Equal(300, thresholds.WindowSeconds);
    }

    [Fact]
    public void AddIngestionServices_registers_bound_thresholds()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Detection:WindowSeconds"] = "5"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddIngestionServices(configuration);

        var registered = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(DetectionThresholds));
        var thresholds = Assert.IsType<DetectionThresholds>(registered.ImplementationInstance);
        Assert.Equal(5, thresholds.WindowSeconds);
        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(DetectionThresholdsWarningService));
    }

    [Fact]
    public async Task Warning_service_logs_when_thresholds_are_non_default()
    {
        var logger = Substitute.For<ILogger<DetectionThresholdsWarningService>>();
        var service = new DetectionThresholdsWarningService(
            new DetectionThresholds { WindowSeconds = 5 },
            logger);

        await service.StartAsync(TestContext.Current.CancellationToken);

        logger.Received().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(state => state.ToString()!.Contains("WindowSeconds=5", StringComparison.Ordinal)),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task Warning_service_does_not_log_for_defaults()
    {
        var logger = Substitute.For<ILogger<DetectionThresholdsWarningService>>();
        var service = new DetectionThresholdsWarningService(new DetectionThresholds(), logger);

        await service.StartAsync(TestContext.Current.CancellationToken);

        logger.DidNotReceive().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }
}
