using HealthTracker.Models;
using HealthTracker.Services;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Data;

/// <summary>
/// EF Core 数据库上下文（SQLite 本地存储）。
/// </summary>
public class HealthDbContext : DbContext
{
    private readonly IDataChangeNotifier? _notifier;

    public HealthDbContext(DbContextOptions<HealthDbContext> options, IDataChangeNotifier? notifier = null)
        : base(options)
    {
        _notifier = notifier;
    }

    /// <summary>导入备份时置为 true，避免写库触发"数据变动自动备份"。</summary>
    public bool SuppressNotifications { get; set; }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var result = await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (!SuppressNotifications)
        {
            _notifier?.NotifyChanged();
        }

        return result;
    }

    public override int SaveChanges()
    {
        var result = base.SaveChanges();

        if (!SuppressNotifications)
        {
            _notifier?.NotifyChanged();
        }

        return result;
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
