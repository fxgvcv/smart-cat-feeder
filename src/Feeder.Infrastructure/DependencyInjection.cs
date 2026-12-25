using Feeder.Application.Abstractions;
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

        services.AddDbContext<FeederDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<ReadingRepository>();
        services.AddScoped<IReadingRepository>(provider => provider.GetRequiredService<ReadingRepository>());
        services.AddScoped<IFeedingEventRepository, FeedingEventRepository>();
        services.AddScoped<IDetectorStateRepository, DetectorStateRepository>();
        services.AddScoped<IDeviceStatusRepository, DeviceStatusRepository>();
        services.AddScoped<IMealReadRepository, MealReadRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }
}
