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

        // 分类：首次升级时写入内置分类，并把没有分类的指标按名称归入默认分类
        await EnsureGroupsAsync(db, cancellationToken).ConfigureAwait(false);
        await AssignMissingGroupsAsync(db, cancellationToken).ConfigureAwait(false);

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
            await EnsureColumnAsync(connection, "HealthMetrics", "GroupId", "TEXT NULL", cancellationToken)
                .ConfigureAwait(false);
            await EnsureColumnAsync(connection, "HealthMetrics", "IsFollowed", "INTEGER NOT NULL DEFAULT 1", cancellationToken)
                .ConfigureAwait(false);
            await EnsureMetricGroupsTableAsync(connection, cancellationToken).ConfigureAwait(false);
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

    private static async Task EnsureMetricGroupsTableAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='MetricGroups';";

            var exists = await check.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (exists is not null and not DBNull)
            {
                return;
            }
        }

        using var create = connection.CreateCommand();
        create.CommandText = """
            CREATE TABLE IF NOT EXISTS "MetricGroups" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_MetricGroups" PRIMARY KEY,
                "Name" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL,
                "IsBuiltIn" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MetricGroups_Name" ON "MetricGroups" ("Name");
            """;
        await create.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>内置分类（医院常见检验分类）。</summary>
    public static List<MetricGroup> CreateDefaultGroups() => new()
    {
        new MetricGroup { Name = "尿常规", SortOrder = 0, IsBuiltIn = true },
        new MetricGroup { Name = "血常规", SortOrder = 1, IsBuiltIn = true },
        new MetricGroup { Name = "肾功能", SortOrder = 2, IsBuiltIn = true },
        new MetricGroup { Name = "电解质与酸碱", SortOrder = 3, IsBuiltIn = true },
        new MetricGroup { Name = "免疫与感染", SortOrder = 4, IsBuiltIn = true },
        new MetricGroup { Name = "营养与代谢", SortOrder = 5, IsBuiltIn = true },
        new MetricGroup { Name = "其他", SortOrder = 6, IsBuiltIn = true }
    };

    /// <summary>默认指标 → 默认分类的映射。</summary>
    public static string GetDefaultGroupName(string metricName) => metricName switch
    {
        "尿蛋白定性" or "24小时尿量" => "尿常规",
        "血红蛋白" => "血常规",
        "血肌酐" or "尿素氮" or "尿酸" or "肾小球滤过率" or "24小时尿蛋白定量" or "尿蛋白/肌酐" => "肾功能",
        "血钾" or "血磷" or "血钙" or "二氧化碳结合力" => "电解质与酸碱",
        "乙肝表面抗原" => "免疫与感染",
        "血清白蛋白" or "甲状旁腺激素" or "空腹血糖" or "体重" => "营养与代谢",
        _ => "其他"
    };

    /// <summary>确保至少存在内置分类。</summary>
    private static async Task EnsureGroupsAsync(HealthDbContext db, CancellationToken cancellationToken)
    {
        if (await db.MetricGroups.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        db.MetricGroups.AddRange(CreateDefaultGroups());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>把没有分类的指标按名称归入默认分类（旧库升级用）。</summary>
    private static async Task AssignMissingGroupsAsync(HealthDbContext db, CancellationToken cancellationToken)
    {
        var groups = await db.MetricGroups.ToListAsync(cancellationToken).ConfigureAwait(false);
        var groupByName = groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);

        var metrics = await db.HealthMetrics
            .Where(m => m.GroupId == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (metrics.Count == 0)
        {
            return;
        }

        foreach (var metric in metrics)
        {
            if (groupByName.TryGetValue(GetDefaultGroupName(metric.Name), out var group))
            {
                metric.GroupId = group.Id;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>按默认分类映射给指标填 GroupId（新库/重置数据用）。</summary>
    public static void AssignDefaultGroups(IEnumerable<HealthMetric> metrics, IReadOnlyList<MetricGroup> groups)
    {
        var groupByName = groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var metric in metrics.Where(m => m.GroupId is null))
        {
            if (groupByName.TryGetValue(GetDefaultGroupName(metric.Name), out var group))
            {
                metric.GroupId = group.Id;
            }
        }
    }

    /// <summary>
    /// 默认指标集合（肾脏病随访常用），不含任何历史记录。
    /// 设置页"载入默认指标"与首次运行的示例数据共用这份定义。
    /// </summary>
    public static List<HealthMetric> CreateDefaultMetrics()
    {
        var metrics = new List<HealthMetric>
        {
            new()
            {
                Name = "体重", Unit = "kg", Type = MetricType.SingleNumeric,
                MinNormal = 45, MaxNormal = 60, ColorHex = "#6C4FC4", SortOrder = 0
            },
            new()
            {
                Name = "血压", Unit = "mmHg", Type = MetricType.DualNumeric,
                MinNormal = 90, MaxNormal = 120, MinNormal2 = 60, MaxNormal2 = 80,
                Value1Label = "收缩压", Value2Label = "舒张压", ColorHex = "#6C4FC4", SortOrder = 1
            },
            new()
            {
                Name = "血肌酐", Unit = "μmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 41, MaxNormal = 111, ColorHex = "#3D7EFF", SortOrder = 2
            },
            new()
            {
                Name = "尿素氮", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 3.2, MaxNormal = 7.1, ColorHex = "#2563EB", SortOrder = 3, IsFollowed = false
            },
            new()
            {
                Name = "尿酸", Unit = "μmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 155, MaxNormal = 428, ColorHex = "#7C3AED", SortOrder = 4
            },
            new()
            {
                Name = "肾小球滤过率", Unit = "ml/min/1.73m²", Type = MetricType.SingleNumeric,
                MinNormal = 90, MaxNormal = 130, ColorHex = "#0F9D86", SortOrder = 5
            },
            new()
            {
                Name = "24小时尿蛋白定量", Unit = "mg/24h", Type = MetricType.SingleNumeric,
                MinNormal = 0, MaxNormal = 150, ColorHex = "#C2410C", SortOrder = 6
            },
            new()
            {
                Name = "尿蛋白/肌酐", Unit = "mg/g", Type = MetricType.SingleNumeric,
                MinNormal = 0, MaxNormal = 300, ColorHex = "#B45309", SortOrder = 7
            },
            new()
            {
                Name = "尿蛋白定性", Unit = string.Empty, Type = MetricType.Categorical,
                ColorHex = "#DB2777", SortOrder = 8,
                CategoryOptions = MetricCategorySerializer.Serialize(
                    MetricCategorySerializer.ParseLabels("-,±,N+", 4)
                        .Select(c => new MetricCategory
                        {
                            Label = c.Label,
                            Level = c.Level,
                            IsAbnormal = c.Level >= 1
                        }))
            },
            new()
            {
                Name = "血清白蛋白", Unit = "g/L", Type = MetricType.SingleNumeric,
                MinNormal = 40, MaxNormal = 55, ColorHex = "#0891B2", SortOrder = 9, IsFollowed = false
            },
            new()
            {
                Name = "血红蛋白", Unit = "g/L", Type = MetricType.SingleNumeric,
                MinNormal = 130, MaxNormal = 175, ColorHex = "#DC2626", SortOrder = 10, IsFollowed = false
            },
            new()
            {
                Name = "血钾", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 3.5, MaxNormal = 5.3, ColorHex = "#EA580C", SortOrder = 11, IsFollowed = false
            },
            new()
            {
                Name = "血磷", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 0.81, MaxNormal = 1.45, ColorHex = "#9333EA", SortOrder = 12, IsFollowed = false
            },
            new()
            {
                Name = "血钙", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 2.11, MaxNormal = 2.52, ColorHex = "#0D9488", SortOrder = 13, IsFollowed = false
            },
            new()
            {
                Name = "二氧化碳结合力", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 22, MaxNormal = 29, ColorHex = "#4F46E5", SortOrder = 14, IsFollowed = false
            },
            new()
            {
                Name = "甲状旁腺激素", Unit = "pg/mL", Type = MetricType.SingleNumeric,
                MinNormal = 15, MaxNormal = 65, ColorHex = "#0891B2", SortOrder = 15, IsFollowed = false
            },
            new()
            {
                Name = "24小时尿量", Unit = "mL", Type = MetricType.SingleNumeric,
                MinNormal = 1000, MaxNormal = 2000, ColorHex = "#0284C7", SortOrder = 16, IsFollowed = false
            },
            new()
            {
                Name = "大便隐血", Unit = string.Empty, Type = MetricType.Categorical,
                ColorHex = "#B91C1C", SortOrder = 17,
                CategoryOptions = MetricCategorySerializer.Serialize(
                    MetricCategorySerializer.ParseLabels("阴性,弱阳性,阳性")
                        .Select(c => new MetricCategory
                        {
                            Label = c.Label,
                            Level = c.Level,
                            IsAbnormal = c.Level >= 1
                        }))
            },
            new()
            {
                Name = "乙肝表面抗原", Unit = string.Empty, Type = MetricType.Boolean,
                ColorHex = "#0EA5E9", SortOrder = 18
            },
            new()
            {
                Name = "空腹血糖", Unit = "mmol/L", Type = MetricType.SingleNumeric,
                MinNormal = 3.9, MaxNormal = 6.1, ColorHex = "#F59E0B", SortOrder = 19, IsFollowed = false
            }
        };

        return metrics;
    }

    /// <summary>
    /// 示例数据：默认指标 + 一组最近三周的历史记录（便于直接看到图表与预警）。
    /// </summary>
    public static async Task SeedDemoDataAsync(HealthDbContext db, CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;

        var groups = await db.MetricGroups.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (groups.Count == 0)
        {
            groups = CreateDefaultGroups();
            db.MetricGroups.AddRange(groups);
        }

        var metrics = CreateDefaultMetrics();
        AssignDefaultGroups(metrics, groups);
        db.HealthMetrics.AddRange(metrics);

        var byName = metrics.ToDictionary(m => m.Name);

        HealthMetric M(string name) => byName[name];

        var records = new List<MetricRecord>();

        void Add(
            string metricName,
            DateTime time,
            double? v1 = null,
            double? v2 = null,
            bool? positive = null,
            string? category = null,
            string? note = null)
            => records.Add(new MetricRecord
            {
                MetricId = M(metricName).Id,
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
            Add("体重", today.AddDays(-daysAgo).AddHours(7).AddMinutes(12), value);
        }

        // 血压：与参考图一致的舒张压/收缩压走势
        var pressureValues = new (int daysAgo, double systolic, double diastolic)[]
        {
            (0, 112, 78), (2, 107, 77), (4, 108, 83), (7, 111, 81),
            (10, 116, 79), (14, 118, 84), (18, 121, 78), (20, 117, 80)
        };
        foreach (var (daysAgo, systolic, diastolic) in pressureValues)
        {
            Add("血压", today.AddDays(-daysAgo).AddHours(6).AddMinutes(14), systolic, diastolic);
        }

        // 血肌酐
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 68.1), (7, 71.4), (14, 69.8), (21, 73.2) })
        {
            Add("血肌酐", today.AddDays(-daysAgo).AddHours(8), value);
        }

        // 24 小时尿蛋白定量（最近一次超标，演示 ↑ 预警）
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 960), (6, 742), (13, 885), (18, 631) })
        {
            Add("24小时尿蛋白定量", today.AddDays(-daysAgo).AddHours(9), value);
        }

        // 肾小球滤过率
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 126.41), (8, 121.8), (15, 129.2) })
        {
            Add("肾小球滤过率", today.AddDays(-daysAgo).AddHours(8).AddMinutes(30), value);
        }

        // 尿蛋白/肌酐（最近一次超标）
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 936.77), (9, 812.4), (16, 905.1) })
        {
            Add("尿蛋白/肌酐", today.AddDays(-daysAgo).AddHours(9).AddMinutes(10), value);
        }

        // 尿酸
        foreach (var (daysAgo, value) in new (int, double)[] { (0, 314.2), (11, 336.7), (19, 302.5) })
        {
            Add("尿酸", today.AddDays(-daysAgo).AddHours(8).AddMinutes(45), value);
        }

        // 尿蛋白定性（-、±、1+、2+ …）
        Add("尿蛋白定性", today.AddDays(-1).AddHours(9), category: "1+", note: "晨尿");
        Add("尿蛋白定性", today.AddDays(-5).AddHours(9), category: "±");
        Add("尿蛋白定性", today.AddDays(-9).AddHours(9), category: "2+", note: "感冒期间");
        Add("尿蛋白定性", today.AddDays(-13).AddHours(9), category: "-", note: "晨尿");
        Add("尿蛋白定性", today.AddDays(-18).AddHours(9), category: "1+");

        // 大便隐血
        Add("大便隐血", today.AddDays(-2).AddHours(10), category: "阴性");
        Add("大便隐血", today.AddDays(-8).AddHours(10), category: "弱阳性");
        Add("大便隐血", today.AddDays(-15).AddHours(10), category: "阴性");

        // 乙肝表面抗原
        Add("乙肝表面抗原", today.AddDays(-3).AddHours(8).AddMinutes(20), positive: false, note: "阴性为正常");
        Add("乙肝表面抗原", today.AddDays(-30).AddHours(8), positive: false);

        db.MetricRecords.AddRange(records);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

