using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Feeder.Mcp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Feeder.Mcp.Tests;

public sealed class McpCompositionTests
{
    [Fact]
    public void AddMcpServices_requires_the_SQL_connection_string()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddMcpServices(configuration));

        Assert.Contains("ConnectionStrings:FeederSql", error.Message, StringComparison.Ordinal);
    }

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
    public void AddMcpServices_registers_bound_thresholds_and_default_device()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Presence:OfflineAfterSeconds"] = "30",
                ["Mcp:DefaultDeviceId"] = "feeder-07"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddMcpServices(configuration);

        var thresholds = Assert.IsType<PresenceThresholds>(
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(PresenceThresholds))
                .ImplementationInstance);
        Assert.Equal(30, thresholds.OfflineAfterSeconds);

        var options = Assert.IsType<McpOptions>(
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(McpOptions))
                .ImplementationInstance);
        Assert.Equal("feeder-07", options.DefaultDeviceId);

        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(PresenceThresholdsWarningService));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(TimeProvider));

        var timeZone = Assert.IsType<TimeZoneInfo>(
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TimeZoneInfo))
                .ImplementationInstance);
        Assert.Equal("America/Sao_Paulo", timeZone.Id);
    }

    [Fact]
    public void Invalid_Feeder_TimeZone_fails_startup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Feeder:TimeZone"] = "Not/A_Real_Zone"
            })
            .Build();
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddMcpServices(configuration));

        Assert.Contains("Feeder:TimeZone", error.Message, StringComparison.Ordinal);
        Assert.Contains("Not/A_Real_Zone", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_Feeder_TimeZone_defaults_to_America_Sao_Paulo()
    {
        var timeZone = FeederTimeZone.Resolve(null);
        Assert.Equal("America/Sao_Paulo", timeZone.Id);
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

    [Fact]
    public void Invalid_default_device_id_fails_startup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Mcp:DefaultDeviceId"] = "scale-1"
            })
            .Build();
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddMcpServices(configuration));

        Assert.Contains("feeder-NN", error.Message, StringComparison.Ordinal);
    }
}
