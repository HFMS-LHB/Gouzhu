using System.Data;
using System.Data.Common;
using HealthTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Data;

/// <summary>
/// 数据库初始化：建库 + 轻量结构升级 + 首次运行时写入示例数据。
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

        // 旧版本数据库缺少新增列时自动补齐（只做追加列的轻量升级，不破坏已有数据）
        await UpgradeSchemaAsync(db, cancellationToken).ConfigureAwait(false);

        if (!await db.HealthMetrics.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            await SeedDemoDataAsync(db, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task UpgradeSchemaAsync(HealthDbContext db, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await EnsureColumnAsync(connection, "HealthMetrics", "CategoryOptions", "TEXT NULL", cancellationToken)
                .ConfigureAwait(false);
            await EnsureColumnAsync(connection, "MetricRecords", "CategoryValue", "TEXT NULL", cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task EnsureColumnAsync(
        DbConnection connection,
        string table,
        string column,
        string definition,
        CancellationToken cancellationToken)
    {
        using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = $"PRAGMA table_info(\"{table}\");";

            using var reader = await pragma.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition};";
        await alter.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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

        // 定性 / 多分类：尿蛋白 -、±、1+、2+、3+、4+（± 及以上视为异常）
        var urineProtein = new HealthMetric
        {
            Name = "尿蛋白定性",
            Unit = string.Empty,
            Type = MetricType.Categorical,
            ColorHex = "#DB2777",
            SortOrder = 7,
            CategoryOptions = MetricCategorySerializer.Serialize(
                MetricCategorySerializer.ParseLabels("-,±,1+,2+,3+,4+")
                    .Select(c => new MetricCategory { Label = c.Label, Level = c.Level, IsAbnormal = c.Level >= 1 }))
        };

        // 定性：大便隐血 阴性 / 弱阳性 / 阳性（阳性档位视为异常）
        var occultBlood = new HealthMetric
        {
            Name = "大便隐血",
            Unit = string.Empty,
            Type = MetricType.Categorical,
            ColorHex = "#B91C1C",
            SortOrder = 8,
            CategoryOptions = MetricCategorySerializer.Serialize(
                MetricCategorySerializer.ParseLabels("阴性,弱阳性,阳性")
                    .Select(c => new MetricCategory { Label = c.Label, Level = c.Level, IsAbnormal = c.Level >= 1 }))
        };

        // 阴阳性：乙肝表面抗原
        var hbsAg = new HealthMetric
        {
            Name = "乙肝表面抗原",
            Unit = string.Empty,
            Type = MetricType.Boolean,
            ColorHex = "#0EA5E9",
            SortOrder = 9
        };

        var metrics = new[]
        {
            weight, bloodPressure, creatinine, protein24H, egfr, proteinCreatinineRatio,
            uricAcid, urineProtein, occultBlood, hbsAg
        };

        db.HealthMetrics.AddRange(metrics);

        var records = new List<MetricRecord>();

        void Add(
            HealthMetric metric,
            DateTime time,
            double? v1 = null,
            double? v2 = null,
            bool? positive = null,
            string? category = null,
            string? note = null)
            => records.Add(new MetricRecord
            {
                MetricId = metric.Id,
                RecordTime = time,
                Value1 = v1,
                Value2 = v2,
                IsPositive = positive,
                CategoryValue = category,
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

        // 尿蛋白定性（-、±、1+、2+ …）
        Add(urineProtein, today.AddDays(-1).AddHours(9), category: "1+", note: "晨尿");
        Add(urineProtein, today.AddDays(-5).AddHours(9), category: "±");
        Add(urineProtein, today.AddDays(-9).AddHours(9), category: "2+", note: "感冒期间");
        Add(urineProtein, today.AddDays(-13).AddHours(9), category: "-", note: "晨尿");
        Add(urineProtein, today.AddDays(-18).AddHours(9), category: "1+");

        // 大便隐血
        Add(occultBlood, today.AddDays(-2).AddHours(10), category: "阴性");
        Add(occultBlood, today.AddDays(-8).AddHours(10), category: "弱阳性");
        Add(occultBlood, today.AddDays(-15).AddHours(10), category: "阴性");

        // 乙肝表面抗原
        Add(hbsAg, today.AddDays(-3).AddHours(8).AddMinutes(20), positive: false, note: "阴性为正常");
        Add(hbsAg, today.AddDays(-30).AddHours(8), positive: false);

        db.MetricRecords.AddRange(records);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
