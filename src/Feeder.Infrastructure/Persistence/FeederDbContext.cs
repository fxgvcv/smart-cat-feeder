using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// EF Core context for readings, meals, refills, and detector state.
/// </summary>
public sealed class FeederDbContext : DbContext
{
    public const int DeviceIdMaxLength = 64;

    public FeederDbContext(DbContextOptions<FeederDbContext> options)
        : base(options)
    {
    }

    public DbSet<ReadingRow> Readings => Set<ReadingRow>();

    public DbSet<MealRow> Meals => Set<MealRow>();

    public DbSet<RefillRow> Refills => Set<RefillRow>();

    public DbSet<DetectorStateRow> DetectorStates => Set<DetectorStateRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReadingRow>(entity =>
        {
            entity.ToTable("Readings");
            entity.HasKey(row => new { row.DeviceId, row.Timestamp });
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength);
            entity.Property(row => row.WeightGrams).HasPrecision(7, 1);
        });

        modelBuilder.Entity<MealRow>(entity =>
        {
            entity.ToTable("Meals");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).UseIdentityColumn();
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength).IsRequired();
            entity.Property(row => row.ConsumedGrams).HasPrecision(7, 1);
            entity.HasIndex(row => new { row.DeviceId, row.StartedAt });
        });

        modelBuilder.Entity<RefillRow>(entity =>
        {
            entity.ToTable("Refills");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).UseIdentityColumn();
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength).IsRequired();
            entity.Property(row => row.AddedGrams).HasPrecision(7, 1);
            entity.HasIndex(row => new { row.DeviceId, row.At });
        });

        modelBuilder.Entity<DetectorStateRow>(entity =>
        {
            entity.ToTable("DetectorStates");
            entity.HasKey(row => row.DeviceId);
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength);
            entity.Property(row => row.StateJson).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(row => row.RowVersion).IsRowVersion();
        });
    }
}
