using HealthTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Data;

/// <summary>
/// 数据库初始化：建库 + 首次运行时写入示例数据，便于直接查看图表效果。
/// </summary>
public interface IDatabaseInitializer
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}

public class DatabaseInitializer : IDatabaseInitializer
{
    private readonly IDbContextFactory<HealthDbContext> _dbFactory;

    public DatabaseInitializer(IDbContextFactory<HealthDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

        if (!await db.HealthMetrics.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            await SeedDemoDataAsync(db, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 示例指标与记录（与需求文档参考图一致的一组常见指标）。
    /// </summary>
    public static async Task SeedDemoDataAsync(HealthDbContext db, CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        var today = now.Date;

        var weight = new HealthMetric
        {
            Name = "体重",
            Unit = "kg",
            Type = MetricType.SingleNumeric,
            MinNormal = 45,
            MaxNormal = 60,
            ColorHex = "#6C4FC4",
            SortOrder = 0
        };

        var bloodPressure = new HealthMetric
        {
            Name = "血压",
            Unit = "mmHg",
            Type = MetricType.DualNumeric,
            MinNormal = 90,
            MaxNormal = 120,
            MinNormal2 = 60,
            MaxNormal2 = 80,
            Value1Label = "收缩压",
            Value2Label = "舒张压",
            ColorHex = "#6C4FC4",
            SortOrder = 1
        };

        var creatinine = new HealthMetric
        {
            Name = "血肌酐",
            Unit = "μmol/L",
            Type = MetricType.SingleNumeric,
            MinNormal = 41,
            MaxNormal = 111,
            ColorHex = "#3D7EFF",
            SortOrder = 2
        };

        var protein24H = new HealthMetric
        {
            Name = "24小时尿蛋白定量",
            Unit = "mg/24h",
            Type = MetricType.SingleNumeric,
            MinNormal = 0,
            MaxNormal = 150,
            ColorHex = "#C2410C",
            SortOrder = 3
        };

        var egfr = new HealthMetric
        {
            Name = "肾小球滤过率",
            Unit = "ml/min/1.73m²",
            Type = MetricType.SingleNumeric,
            MinNormal = 90,
            MaxNormal = 130,
            ColorHex = "#0F9D86",
            SortOrder = 4
        };

        var proteinCreatinineRatio = new HealthMetric
        {
            Name = "尿蛋白/肌酐",
            Unit = "mg/g",
            Type = MetricType.SingleNumeric,
            MinNormal = 0,
            MaxNormal = 300,
            ColorHex = "#B45309",
            SortOrder = 5
        };

        var uricAcid = new HealthMetric
        {
            Name = "尿酸",
            Unit = "μmol/L",
            Type = MetricType.SingleNumeric,
            MinNormal = 155,
            MaxNormal = 428,
            ColorHex = "#7C3AED",
            SortOrder = 6
        };

        var urineProtein = new HealthMetric
        {
            Name = "尿蛋白定性",
            Unit = string.Empty,
            Type = MetricType.Boolean,
            ColorHex = "#DB2777",
            SortOrder = 7
        };

        var metrics = new[]
        {
            weight, bloodPressure, creatinine, protein24H,
            egfr, proteinCreatinineRatio, uricAcid, urineProtein
        };

        db.HealthMetrics.AddRange(metrics);

        var records = new List<MetricRecord>();

        void Add(HealthMetric metric, DateTime time, double? v1 = null, double? v2 = null, bool? positive = null, string? note = null)
            => records.Add(new MetricRecord
            {
                MetricId = metric.Id,
                RecordTime = time,
                Value1 = v1,
                Value2 = v2,
                IsPositive = positive,
                Note = note
            });

        // 体重：近三周，隔几天一次
        var weightValues = new (int daysAgo, double value)[]
        {
            (0, 52.0), (2, 51.6), (5, 51.9), (8, 52.3), (12, 52.1), (16, 52.6), (20, 52.4)
        };
        foreach (var (daysAgo, value) in weightValues)
        {
            Add(weight, today.AddDays(-daysAgo).AddHours(7).AddMinutes(12), value);
        }

        // 血压：与参考图一致的舒张压/收缩压走势
        var pressureValues = new (int daysAgo, double systolic, double diastolic)[]
        {
            (0, 112, 78), (2, 107, 77), (4, 108, 83), (7, 111, 81),
            (10, 116, 79), (14, 118, 84), (18, 121, 78), (20, 117, 80)
        };
        foreach (var (daysAgo, systolic, diastolic) in pressureValues)
        {
            Add(bloodPressure, today.AddDays(-daysAgo).AddHours(6).AddMinutes(14), systolic, diastolic);
        }

        // 血肌酐
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 68.1), (7, 71.4), (14, 69.8), (21, 73.2) })
        {
            Add(creatinine, today.AddDays(-daysAgo).AddHours(8), value);
        }

        // 24 小时尿蛋白定量（最近一次超标，演示 ↑ 预警）
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 960), (6, 742), (13, 885), (18, 631) })
        {
            Add(protein24H, today.AddDays(-daysAgo).AddHours(9), value);
        }

        // 肾小球滤过率
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 126.41), (8, 121.8), (15, 129.2) })
        {
            Add(egfr, today.AddDays(-daysAgo).AddHours(8).AddMinutes(30), value);
        }

        // 尿蛋白/肌酐（最近一次超标）
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 936.77), (9, 812.4), (16, 905.1) })
        {
            Add(proteinCreatinineRatio, today.AddDays(-daysAgo).AddHours(9).AddMinutes(10), value);
        }

        // 尿酸
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 314.2), (11, 336.7), (19, 302.5) })
        {
            Add(uricAcid, today.AddDays(-daysAgo).AddHours(8).AddMinutes(45), value);
        }

        // 尿蛋白定性（阴阳性）
        Add(urineProtein, today.AddHours(9).AddMinutes(20), positive: false, note: "晨尿");
        Add(urineProtein, today.AddDays(-7).AddHours(9), positive: true, note: "晨尿，复查");
        Add(urineProtein, today.AddDays(-14).AddHours(9).AddMinutes(5), positive: false);

        db.MetricRecords.AddRange(records);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
