using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class DetectionThresholdsConfigurationTests
{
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
}
