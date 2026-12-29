using Feeder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Feeder.Infrastructure.IntegrationTests;

/// <summary>
/// One SQL Server container for the collection. Migrations run once; tests clean tables.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04";

    private MsSqlContainer? _container;

    public string ConnectionString =>
        _container?.GetConnectionString()
        ?? throw new InvalidOperationException("The SQL Server container has not started.");

    public async ValueTask InitializeAsync()
    {
        _container = new MsSqlBuilder(Image)
            .Build();

        await _container.StartAsync().ConfigureAwait(false);

        await using var db = CreateContext();
        await db.Database.MigrateAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync().ConfigureAwait(false);
        }
    }

    public FeederDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<FeederDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new FeederDbContext(options);
    }

    public async Task ResetTablesAsync(CancellationToken cancellationToken)
    {
        await using var db = CreateContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM [Readings];
            DELETE FROM [Meals];
            DELETE FROM [Refills];
            DELETE FROM [DetectorStates];
            DELETE FROM [DeviceStatuses];
            DELETE FROM [TareRequests];
            """,
            cancellationToken).ConfigureAwait(false);
    }
}
