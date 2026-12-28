using Microsoft.EntityFrameworkCore;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// EF Core context for readings, meals, refills, detector state, device status, and tare requests.
/// </summary>
public sealed class FeederDbContext : DbContext
{
    public const int DeviceIdMaxLength = 64;
    public const int FirmwareMaxLength = 32;
    public const int RequestIdMaxLength = 36;
    public const int TareStatusMaxLength = 16;
    public const int ErrorCodeMaxLength = 32;

    public FeederDbContext(DbContextOptions<FeederDbContext> options)
        : base(options)
    {
    }

    public DbSet<ReadingRow> Readings => Set<ReadingRow>();

    public DbSet<MealRow> Meals => Set<MealRow>();

    public DbSet<RefillRow> Refills => Set<RefillRow>();

    public DbSet<DetectorStateRow> DetectorStates => Set<DetectorStateRow>();

    public DbSet<DeviceStatusRow> DeviceStatuses => Set<DeviceStatusRow>();

    public DbSet<TareRequestRow> TareRequests => Set<TareRequestRow>();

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

        modelBuilder.Entity<DeviceStatusRow>(entity =>
        {
            entity.ToTable("DeviceStatuses");
            entity.HasKey(row => row.DeviceId);
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength);
            entity.Property(row => row.Firmware).HasMaxLength(FirmwareMaxLength);
            entity.Property(row => row.CalibrationFactor).HasPrecision(18, 4);
            entity.Property(row => row.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<TareRequestRow>(entity =>
        {
            entity.ToTable("TareRequests");
            entity.HasKey(row => row.RequestId);
            entity.Property(row => row.RequestId).HasMaxLength(RequestIdMaxLength);
            entity.Property(row => row.DeviceId).HasMaxLength(DeviceIdMaxLength).IsRequired();
            entity.Property(row => row.Status).HasMaxLength(TareStatusMaxLength).IsRequired();
            entity.Property(row => row.ErrorCode).HasMaxLength(ErrorCodeMaxLength);
            entity.HasIndex(row => row.DeviceId);
        });
    }
}
