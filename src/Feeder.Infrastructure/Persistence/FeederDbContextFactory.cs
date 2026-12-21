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
        var connectionString =
            Environment.GetEnvironmentVariable("FEEDER_SQL_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=feeder;User Id=sa;Password=Your_password123;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<FeederDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new FeederDbContext(options);
    }
}
