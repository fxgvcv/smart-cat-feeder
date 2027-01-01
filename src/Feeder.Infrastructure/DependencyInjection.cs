using Feeder.Application.Abstractions;
using Feeder.Infrastructure.Messaging;
using Feeder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Infrastructure;

/// <summary>
/// Registers SQL persistence for the Application ports.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds <see cref="FeederDbContext"/> and the scoped repository implementations.
    /// </summary>
    public static IServiceCollection AddFeederInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<FeederDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
        services.AddScoped<ReadingRepository>();
        services.AddScoped<IReadingRepository>(provider => provider.GetRequiredService<ReadingRepository>());
        services.AddScoped<IFeedingEventRepository, FeedingEventRepository>();
        services.AddScoped<IDetectorStateRepository, DetectorStateRepository>();
        services.AddScoped<IDeviceStatusRepository, DeviceStatusRepository>();
        services.AddScoped<IMealReadRepository, MealReadRepository>();
        services.AddScoped<ITareRequestRepository, TareRequestRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }

    /// <summary>
    /// Registers the MQTT tare publisher used by the Commands Function.
    /// </summary>
    public static IServiceCollection AddFeederMqttTarePublisher(
        this IServiceCollection services,
        MqttBrokerOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(options);
        services.AddSingleton<ITareCommandPublisher, MqttTareCommandPublisher>();
        return services;
    }
}
