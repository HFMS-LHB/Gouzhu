using Gouzhu.Data;
using Gouzhu.Models;
using Microsoft.EntityFrameworkCore;

namespace Gouzhu.Services;

/// <summary>
/// 指标与记录的数据访问服务（EF Core + SQLite）。
/// </summary>
public interface IHealthMetricService
{
    Task<IReadOnlyList<HealthMetric>> GetMetricsAsync(
        bool onlyFollowed = false,
        CancellationToken cancellationToken = default);

    Task<HealthMetric?> GetMetricAsync(string metricId, CancellationToken cancellationToken = default);

    Task SaveMetricAsync(HealthMetric metric, CancellationToken cancellationToken = default);

    Task DeleteMetricAsync(string metricId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MetricRecord>> GetRecordsAsync(
        string metricId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);

    Task<MetricRecord?> GetRecordAsync(string recordId, CancellationToken cancellationToken = default);

    Task<MetricRecord?> GetLatestRecordAsync(string metricId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, MetricRecord>> GetLatestRecordsAsync(
        IEnumerable<string> metricIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, int>> GetRecordCountsAsync(CancellationToken cancellationToken = default);

    Task SaveRecordAsync(MetricRecord record, CancellationToken cancellationToken = default);

    Task DeleteRecordAsync(string recordId, CancellationToken cancellationToken = default);

    Task ClearAllDataAsync(CancellationToken cancellationToken = default);

    Task ResetDemoDataAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 载入默认指标（不含历史数据）：跳过已存在的同名指标，返回新增数量。
    /// </summary>
    Task<int> AddDefaultMetricsAsync(CancellationToken cancellationToken = default);

    /// <summary>获取全部分类（按排序号）。</summary>
    Task<IReadOnlyList<MetricGroup>> GetGroupsAsync(CancellationToken cancellationToken = default);

    /// <summary>新建分类；同名分类已存在时直接返回已有分类。</summary>
    Task<MetricGroup> AddGroupAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>重命名分类（名称重复时返回 false）。</summary>
    Task<bool> RenameGroupAsync(string groupId, string newName, CancellationToken cancellationToken = default);

    /// <summary>删除分类，分类下的指标移到"未分类"（记录保留）。</summary>
    Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>保存分类顺序（传入按新顺序排列的分类 Id）。</summary>
    Task SaveGroupSortOrdersAsync(IReadOnlyList<string> orderedGroupIds, CancellationToken cancellationToken = default);

    /// <summary>保存仪表盘卡片顺序（传入按新顺序排列的指标 Id）。</summary>
    Task SaveSortOrdersAsync(IReadOnlyList<string> orderedMetricIds, CancellationToken cancellationToken = default);

    /// <summary>设置指标是否在健康管理页展示（关注 / 取消关注）。</summary>
    Task SetFollowedAsync(string metricId, bool isFollowed, CancellationToken cancellationToken = default);
}

public class HealthMetricService : IHealthMetricService
{
    private readonly IDbContextFactory<HealthDbContext> _dbFactory;

    public HealthMetricService(IDbContextFactory<HealthDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<HealthMetric>> GetMetricsAsync(
        bool onlyFollowed = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.HealthMetrics.AsNoTracking();

        if (onlyFollowed)
        {
            query = query.Where(m => m.IsFollowed);
        }

        return await query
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
            existing.GroupId = metric.GroupId;
            existing.IsFollowed = metric.IsFollowed;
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

    public async Task<MetricRecord?> GetRecordAsync(string recordId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.MetricRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == recordId, cancellationToken)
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
            existing.CategoryValue = record.CategoryValue;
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
        await db.MetricGroups.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ResetDemoDataAsync(CancellationToken cancellationToken = default)
    {
        await ClearAllDataAsync(cancellationToken).ConfigureAwait(false);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await DatabaseInitializer.SeedDemoDataAsync(db, cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> AddDefaultMetricsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var existingNames = await db.HealthMetrics
            .AsNoTracking()
            .Select(m => m.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var candidates = DatabaseInitializer.CreateDefaultMetrics()
            .Where(m => !existingNames.Contains(m.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (candidates.Count == 0)
        {
            return 0;
        }

        // 排到现有指标之后，保持仪表盘顺序稳定
        var maxOrder = await db.HealthMetrics.AnyAsync(cancellationToken).ConfigureAwait(false)
            ? await db.HealthMetrics.MaxAsync(m => m.SortOrder, cancellationToken).ConfigureAwait(false)
            : -1;

        for (var i = 0; i < candidates.Count; i++)
        {
            candidates[i].SortOrder = maxOrder + 1 + i;
        }

        var groups = await db.MetricGroups.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (groups.Count == 0)
        {
            groups = DatabaseInitializer.CreateDefaultGroups();
            db.MetricGroups.AddRange(groups);
        }

        DatabaseInitializer.AssignDefaultGroups(candidates, groups);

        db.HealthMetrics.AddRange(candidates);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return candidates.Count;
    }

    public async Task<IReadOnlyList<MetricGroup>> GetGroupsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.MetricGroups
            .AsNoTracking()
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<MetricGroup> AddGroupAsync(string name, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var existing = await db.MetricGroups
            .FirstOrDefaultAsync(g => g.Name == trimmed, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return existing;
        }

        var nextOrder = await db.MetricGroups.AnyAsync(cancellationToken).ConfigureAwait(false)
            ? await db.MetricGroups.MaxAsync(g => g.SortOrder, cancellationToken).ConfigureAwait(false) + 1
            : 0;

        var group = new MetricGroup
        {
            Name = trimmed,
            SortOrder = nextOrder,
            IsBuiltIn = false
        };

        db.MetricGroups.Add(group);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return group;
    }

    public async Task<bool> RenameGroupAsync(
        string groupId,
        string newName,
        CancellationToken cancellationToken = default)
    {
        var trimmed = newName.Trim();

        if (trimmed.Length == 0)
        {
            return false;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var group = await db.MetricGroups
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            .ConfigureAwait(false);

        if (group is null)
        {
            return false;
        }

        var duplicated = await db.MetricGroups
            .AnyAsync(g => g.Id != groupId && g.Name == trimmed, cancellationToken)
            .ConfigureAwait(false);

        if (duplicated)
        {
            return false;
        }

        group.Name = trimmed;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    public async Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var group = await db.MetricGroups
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            .ConfigureAwait(false);

        if (group is null)
        {
            return;
        }

        // 分类下的指标保留，只把归属清空（显示为"未分类"）
        var metrics = await db.HealthMetrics
            .Where(m => m.GroupId == groupId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var metric in metrics)
        {
            metric.GroupId = null;
        }

        db.MetricGroups.Remove(group);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveGroupSortOrdersAsync(
        IReadOnlyList<string> orderedGroupIds,
        CancellationToken cancellationToken = default)
    {
        if (orderedGroupIds.Count == 0)
        {
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var orderById = orderedGroupIds
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index);

        var groups = await db.MetricGroups.ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var group in groups)
        {
            if (orderById.TryGetValue(group.Id, out var order))
            {
                group.SortOrder = order;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveSortOrdersAsync(
        IReadOnlyList<string> orderedMetricIds,
        CancellationToken cancellationToken = default)
    {
        if (orderedMetricIds.Count == 0)
        {
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var orderById = orderedMetricIds
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index);

        var metrics = await db.HealthMetrics.ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var metric in metrics)
        {
            if (orderById.TryGetValue(metric.Id, out var order))
            {
                metric.SortOrder = order;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetFollowedAsync(
        string metricId,
        bool isFollowed,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var metric = await db.HealthMetrics
            .FirstOrDefaultAsync(m => m.Id == metricId, cancellationToken)
            .ConfigureAwait(false);

        if (metric is null)
        {
            return;
        }

        metric.IsFollowed = isFollowed;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
