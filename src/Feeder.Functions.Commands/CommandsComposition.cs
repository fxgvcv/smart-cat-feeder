using Feeder.Application.Commands;
using Feeder.Application.Queries;
using Feeder.Infrastructure;
using Feeder.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Functions.Commands;

/// <summary>
/// Registers RequestTare, GetTareRequest, SQL, and the MQTT tare publisher.
/// </summary>
public static class CommandsComposition
{
    public static IServiceCollection AddCommandsServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("FeederSql");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:FeederSql is required. In Azure it uses Authentication=Active Directory Managed Identity and no password.");
        }

        var host = configuration["Mqtt:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("Mqtt:Host is required.");
        }

        var port = 1883;
        var portText = configuration["Mqtt:Port"];
        if (!string.IsNullOrWhiteSpace(portText) && !int.TryParse(portText, out port))
        {
            throw new InvalidOperationException("Mqtt:Port must be an integer.");
        }

        var clientId = configuration["Mqtt:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
        {
            clientId = MqttBrokerOptions.DefaultClientId;
        }

        var useTls = bool.TryParse(configuration["Mqtt:UseTls"], out var tls) && tls;

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<RequestTare>();
        services.AddScoped<GetTareRequest>();
        services.AddFeederInfrastructure(connectionString);
        services.AddFeederMqttTarePublisher(
            new MqttBrokerOptions
            {
                Host = host,
                Port = port,
                ClientId = clientId,
                UseTls = useTls
            });
        return services;
    }
}
