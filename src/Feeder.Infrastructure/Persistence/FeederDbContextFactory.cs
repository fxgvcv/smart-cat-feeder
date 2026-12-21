using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Design-time factory so <c>dotnet ef migrations</c> can create <see cref="FeederDbContext"/>.
/// </summary>
public sealed class FeederDbContextFactory : IDesignTimeDbContextFactory<FeederDbContext>
{
    public FeederDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("FEEDER_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "FEEDER_SQL_CONNECTION_STRING is not set. Set it before running design-time EF tools, " +
                "for example: export FEEDER_SQL_CONNECTION_STRING=\"Server=localhost;Database=feeder;Integrated Security=false\". " +
                "dotnet ef migrations add does not open a connection.");
        }

        var options = new DbContextOptionsBuilder<FeederDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new FeederDbContext(options);
    }
}
