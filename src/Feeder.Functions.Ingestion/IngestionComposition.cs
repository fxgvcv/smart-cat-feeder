using Feeder.Application.Ingestion;
using Feeder.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Registers the ingestion use case, mapper, and SQL adapters.
/// </summary>
public static class IngestionComposition
{
    public static IServiceCollection AddIngestionServices(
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

        // Application has no DI helper; the entry registers the use case.
        services.AddScoped<ProcessTelemetryBatch>();
        services.AddSingleton<TelemetryEventMapper>();
        services.AddScoped<TelemetryBatchProcessor>();
        services.AddFeederInfrastructure(connectionString);
        return services;
    }
}
