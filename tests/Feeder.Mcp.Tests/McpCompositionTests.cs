using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;
using Feeder.Mcp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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

    [Fact]
    public void Missing_tare_and_commands_settings_use_local_defaults()
    {
        var configuration = new ConfigurationBuilder().Build();

        var tare = McpComposition.BindTareOptions(configuration);
        var commands = McpComposition.BindCommandsOptions(configuration);

        Assert.Equal(15, tare.WaitSeconds);
        Assert.Equal("http://127.0.0.1:7072", commands.BaseUrl);
        Assert.Null(commands.FunctionKey);
        Assert.Equal("http://127.0.0.1:7072/", McpComposition.NormalizeBaseUrl(commands.BaseUrl).ToString());
    }

    [Fact]
    public void Invalid_Tare_WaitSeconds_fails_startup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tare:WaitSeconds"] = "0"
            })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => McpComposition.BindTareOptions(configuration));

        Assert.Contains("Tare:WaitSeconds", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_Commands_BaseUrl_fails_startup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Commands:BaseUrl"] = "not-a-url"
            })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => McpComposition.BindCommandsOptions(configuration));

        Assert.Contains("Commands:BaseUrl", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddMcpServices_registers_tare_scale_dependencies()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Tare:WaitSeconds"] = "20",
                ["Commands:BaseUrl"] = "http://127.0.0.1:7072"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddMcpServices(configuration);

        var tare = Assert.IsType<Feeder.Application.Commands.TareScaleOptions>(
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(Feeder.Application.Commands.TareScaleOptions))
                .ImplementationInstance);
        Assert.Equal(20, tare.WaitSeconds);
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(Feeder.Application.Queries.GetTareRequest));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(Feeder.Application.Commands.TareScale));
        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(Feeder.Application.Abstractions.ICommandsTareClient));
    }
}
