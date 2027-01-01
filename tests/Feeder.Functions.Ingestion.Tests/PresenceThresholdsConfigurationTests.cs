using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class PresenceThresholdsConfigurationTests
{
    [Fact]
    public void AddIngestionServices_registers_bound_thresholds()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Presence:OfflineAfterSeconds"] = "30"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddIngestionServices(configuration);

        var registered = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(PresenceThresholds));
        var thresholds = Assert.IsType<PresenceThresholds>(registered.ImplementationInstance);
        Assert.Equal(30, thresholds.OfflineAfterSeconds);
        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(PresenceThresholdsWarningService));
    }
}
