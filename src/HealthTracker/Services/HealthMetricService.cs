using HealthTracker.Data;
using HealthTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Services;

/// <summary>
/// 指标与记录的数据访问服务（EF Core + SQLite）。
/// </summary>
public interface IHealthMetricService
{
    Task<IReadOnlyList<HealthMetric>> GetMetricsAsync(CancellationToken cancellationToken = default);

    Task<HealthMetric?> GetMetricAsync(string metricId, CancellationToken cancellationToken = default);

    Task SaveMetricAsync(HealthMetric metric, CancellationToken cancellationToken = default);

    Task DeleteMetricAsync(string metricId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MetricRecord>> GetRecordsAsync(
        string metricId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);

    Task<MetricRecord?> GetLatestRecordAsync(string metricId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, MetricRecord>> GetLatestRecordsAsync(
        IEnumerable<string> metricIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, int>> GetRecordCountsAsync(CancellationToken cancellationToken = default);

    Task SaveRecordAsync(MetricRecord record, CancellationToken cancellationToken = default);

    Task DeleteRecordAsync(string recordId, CancellationToken cancellationToken = default);

    Task ClearAllDataAsync(CancellationToken cancellationToken = default);

    Task ResetDemoDataAsync(CancellationToken cancellationToken = default);
}

public class HealthMetricService : IHealthMetricService
{
    private readonly IDbContextFactory<HealthDbContext> _dbFactory;

    public HealthMetricService(IDbContextFactory<HealthDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<HealthMetric>> GetMetricsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.HealthMetrics
            .AsNoTracking()
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<HealthMetric?> GetMetricAsync(string metricId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(metricId))
        {
            return null;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.HealthMetrics
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == metricId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveMetricAsync(HealthMetric metric, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metric);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var existing = await db.HealthMetrics
            .FirstOrDefaultAsync(m => m.Id == metric.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            var nextOrder = await db.HealthMetrics.AnyAsync(cancellationToken).ConfigureAwait(false)
                ? await db.HealthMetrics.MaxAsync(m => m.SortOrder, cancellationToken).ConfigureAwait(false) + 1
                : 0;

            metric.SortOrder = nextOrder;
            db.HealthMetrics.Add(metric);
        }
        else
        {
            existing.Name = metric.Name;
            existing.Unit = metric.Unit;
            existing.Type = metric.Type;
            existing.MinNormal = metric.MinNormal;
            existing.MaxNormal = metric.MaxNormal;
            existing.MinNormal2 = metric.MinNormal2;
            existing.MaxNormal2 = metric.MaxNormal2;
            existing.ColorHex = metric.ColorHex;
            existing.Value1Label = metric.Value1Label;
            existing.Value2Label = metric.Value2Label;
            existing.CategoryOptions = metric.CategoryOptions;
            existing.SortOrder = metric.SortOrder;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteMetricAsync(string metricId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var metric = await db.HealthMetrics
            .FirstOrDefaultAsync(m => m.Id == metricId, cancellationToken)
            .ConfigureAwait(false);

        if (metric is null)
        {
            return;
        }

        db.HealthMetrics.Remove(metric);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MetricRecord>> GetRecordsAsync(
        string metricId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.MetricRecords.AsNoTracking().Where(r => r.MetricId == metricId);

        if (from.HasValue)
        {
            query = query.Where(r => r.RecordTime >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(r => r.RecordTime <= to.Value);
        }

        return await query
            .OrderByDescending(r => r.RecordTime)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<MetricRecord?> GetLatestRecordAsync(string metricId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.MetricRecords
            .AsNoTracking()
            .Where(r => r.MetricId == metricId)
            .OrderByDescending(r => r.RecordTime)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<string, MetricRecord>> GetLatestRecordsAsync(
        IEnumerable<string> metricIds,
        CancellationToken cancellationToken = default)
    {
        var ids = metricIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<string, MetricRecord>();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var records = await db.MetricRecords
            .AsNoTracking()
            .Where(r => ids.Contains(r.MetricId))
            .OrderByDescending(r => r.RecordTime)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return records
            .GroupBy(r => r.MetricId)
            .ToDictionary(g => g.Key, g => g.First());
    }

    public async Task<IReadOnlyDictionary<string, int>> GetRecordCountsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.MetricRecords
            .AsNoTracking()
            .GroupBy(r => r.MetricId)
            .Select(g => new { MetricId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.MetricId, x => x.Count, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveRecordAsync(MetricRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var existing = await db.MetricRecords
            .FirstOrDefaultAsync(r => r.Id == record.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            db.MetricRecords.Add(record);
        }
        else
        {
            existing.MetricId = record.MetricId;
            existing.RecordTime = record.RecordTime;
            existing.Value1 = record.Value1;
            existing.Value2 = record.Value2;
            existing.IsPositive = record.IsPositive;
            existing.Note = record.Note;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteRecordAsync(string recordId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var record = await db.MetricRecords
            .FirstOrDefaultAsync(r => r.Id == recordId, cancellationToken)
            .ConfigureAwait(false);

        if (record is null)
        {
            return;
        }

        db.MetricRecords.Remove(record);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ClearAllDataAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await db.MetricRecords.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.HealthMetrics.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ResetDemoDataAsync(CancellationToken cancellationToken = default)
    {
        await ClearAllDataAsync(cancellationToken).ConfigureAwait(false);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await DatabaseInitializer.SeedDemoDataAsync(db, cancellationToken).ConfigureAwait(false);
    }
}
