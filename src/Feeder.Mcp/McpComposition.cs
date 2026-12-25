using Feeder.Application.Queries;
using Feeder.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Mcp;

/// <summary>
/// Registers meal and presence queries, SQL adapters, clock, time zone, and MCP options.
/// </summary>
public static class McpComposition
{
    public static IServiceCollection AddMcpServices(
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

        var presenceThresholds = PresenceThresholdsConfiguration.Bind(configuration);
        services.AddSingleton(presenceThresholds);
        services.AddSingleton(TimeProvider.System);
        services.AddHostedService<PresenceThresholdsWarningService>();

        var mcpOptions = configuration.GetSection(McpOptions.SectionName).Get<McpOptions>() ?? new McpOptions();
        if (string.IsNullOrWhiteSpace(mcpOptions.DefaultDeviceId))
        {
            mcpOptions = new McpOptions();
        }

        if (!DeviceIdFormat.IsValid(mcpOptions.DefaultDeviceId))
        {
            throw new InvalidOperationException(
                $"Mcp:DefaultDeviceId must match feeder-NN (for example feeder-01). Received '{mcpOptions.DefaultDeviceId}'.");
        }

        services.AddSingleton(mcpOptions);

        var timeZone = FeederTimeZone.Resolve(configuration[FeederTimeZone.ConfigurationKey]);
        services.AddSingleton(timeZone);

        services.AddScoped<GetDevicePresence>();
        services.AddScoped<GetMeals>();
        services.AddFeederInfrastructure(connectionString);
        return services;
    }
}
