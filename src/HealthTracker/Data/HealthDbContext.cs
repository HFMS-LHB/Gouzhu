using HealthTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Data;

/// <summary>
/// EF Core 数据库上下文（SQLite 本地存储）。
/// </summary>
public class HealthDbContext : DbContext
{
    public HealthDbContext(DbContextOptions<HealthDbContext> options) : base(options)
    {
    }

    public DbSet<HealthMetric> HealthMetrics => Set<HealthMetric>();

    public DbSet<MetricRecord> MetricRecords => Set<MetricRecord>();

    public DbSet<MetricGroup> MetricGroups => Set<MetricGroup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<HealthMetric>(entity =>
        {
            entity.ToTable("HealthMetrics");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).IsRequired();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Unit).HasMaxLength(32);
            entity.Property(e => e.ColorHex).HasMaxLength(16);
            entity.Property(e => e.CategoryOptions).HasMaxLength(2048);
            entity.Property(e => e.GroupId).HasMaxLength(64);
            entity.Property(e => e.Type).HasConversion<int>();
        });

        modelBuilder.Entity<MetricRecord>(entity =>
        {
            entity.ToTable("MetricRecords");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).IsRequired();
            entity.Property(e => e.Note).HasMaxLength(512);
            entity.Property(e => e.CategoryValue).HasMaxLength(64);
            entity.HasIndex(e => e.MetricId);
            entity.HasIndex(e => e.RecordTime);

            entity.HasOne<HealthMetric>()
                .WithMany()
                .HasForeignKey(e => e.MetricId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MetricGroup>(entity =>
        {
            entity.ToTable("MetricGroups");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).IsRequired();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(32);
            entity.HasIndex(e => e.Name).IsUnique();
        });
    }
}
