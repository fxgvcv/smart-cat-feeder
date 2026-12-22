using Feeder.Application.Ingestion;
using Feeder.Domain.Services;
using Feeder.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Registers the ingestion use case and SQL adapters.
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

        var thresholds = DetectionThresholdsConfiguration.Bind(configuration);
        services.AddSingleton(thresholds);
        services.AddHostedService<DetectionThresholdsWarningService>();

        // Also write to stderr so `func start` shows the warning even when category filters hide ILogger.
        var warning = DetectionThresholdsBinding.NonDefaultWarning(thresholds);
        if (warning is not null)
        {
            Console.Error.WriteLine($"warn: {warning}");
        }

        // Application has no DI helper; the entry registers the use case.
        services.AddScoped<ProcessTelemetryBatch>();
        services.AddScoped<TelemetryBatchProcessor>();
        services.AddFeederInfrastructure(connectionString);
        return services;
    }
}
