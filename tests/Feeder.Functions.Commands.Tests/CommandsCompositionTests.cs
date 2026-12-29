using Feeder.Application.Commands;
using Feeder.Functions.Commands;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Functions.Commands.Tests;

public sealed class CommandsCompositionTests
{
    [Fact]
    public void Registers_RequestTare_when_sql_and_mqtt_are_configured()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Mqtt:Host"] = "127.0.0.1",
                ["Mqtt:Port"] = "1883"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddCommandsServices(configuration);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(RequestTare));
    }

    [Fact]
    public void Throws_when_mqtt_host_is_missing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;"
            })
            .Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddCommandsServices(configuration));
        Assert.Contains("Mqtt:Host", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Throws_when_sql_connection_string_is_missing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mqtt:Host"] = "127.0.0.1"
            })
            .Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddCommandsServices(configuration));
        Assert.Contains("FeederSql", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Throws_when_mqtt_port_is_not_an_integer()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;",
                ["Mqtt:Host"] = "127.0.0.1",
                ["Mqtt:Port"] = "nope"
            })
            .Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddCommandsServices(configuration));
        Assert.Contains("Mqtt:Port", exception.Message, StringComparison.Ordinal);
    }
}
