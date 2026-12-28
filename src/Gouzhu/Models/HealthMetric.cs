using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Gouzhu.Models;

/// <summary>
/// 健康指标定义实体（用户配置）。对应数据库表 HealthMetrics。
/// </summary>
[Table("HealthMetrics")]
public class HealthMetric
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>指标名称，如 "血压"、"24小时尿蛋白"。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>单位，如 "mmHg"、"mg/24h"。</summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>指标数据类型。</summary>
    public MetricType Type { get; set; } = MetricType.SingleNumeric;

    /// <summary>正常参考范围下限（第一个数值）。为空表示不限。</summary>
    public double? MinNormal { get; set; }

    /// <summary>正常参考范围上限（第一个数值）。为空表示不限。</summary>
    public double? MaxNormal { get; set; }

    /// <summary>正常参考范围下限（双数值指标的第二数值，如舒张压）。</summary>
    public double? MinNormal2 { get; set; }

    /// <summary>正常参考范围上限（双数值指标的第二数值，如舒张压）。</summary>
    public double? MaxNormal2 { get; set; }

    /// <summary>指标主题色（#RRGGBB）。</summary>
    public string ColorHex { get; set; } = "#6C4FC4";

    /// <summary>双数值指标中第一个数值的显示名（如 "收缩压"）。</summary>
    public string? Value1Label { get; set; }

    /// <summary>双数值指标中第二个数值的显示名（如 "舒张压"）。</summary>
    public string? Value2Label { get; set; }

    /// <summary>
    /// 定性 / 多分类指标的档位定义（JSON 数组，见 <see cref="MetricCategory"/>）。
    /// 例如：[{"label":"-","level":0,"isAbnormal":false},{"label":"1+","level":1,"isAbnormal":true}]。
    /// </summary>
    public string? CategoryOptions { get; set; }

    /// <summary>所属分类（对应 <see cref="MetricGroup"/>，为空表示未分类）。</summary>
    public string? GroupId { get; set; }

    /// <summary>是否在健康管理（仪表盘）页面展示，即用户"关注"的指标。</summary>
    public bool IsFollowed { get; set; } = true;

    /// <summary>仪表盘中的排序序号（升序）。</summary>
    public int SortOrder { get; set; }

    /// <summary>解析后的档位列表（定性指标使用）。</summary>
    [NotMapped]
    public IReadOnlyList<MetricCategory> Categories => MetricCategorySerializer.Deserialize(CategoryOptions);

    /// <summary>第一个数值的显示名（定性指标的显示名固定为"结果"）。</summary>
    [NotMapped]
    public string PrimaryLabel => Type switch
    {
        MetricType.Boolean or MetricType.Categorical => "结果",
        _ => string.IsNullOrWhiteSpace(Value1Label) ? "数值" : Value1Label!
    };

    /// <summary>第二个数值的显示名。</summary>
    [NotMapped]
    public string SecondaryLabel =>
        string.IsNullOrWhiteSpace(Value2Label) ? "数值2" : Value2Label!;

    /// <summary>是否配置了第一数值的正常范围。</summary>
    [NotMapped]
    public bool HasPrimaryRange => MinNormal.HasValue || MaxNormal.HasValue;

    /// <summary>是否配置了第二数值的正常范围。</summary>
    [NotMapped]
    public bool HasSecondaryRange => MinNormal2.HasValue || MaxNormal2.HasValue;

    /// <summary>正常范围 / 正常档位的可读文本，如 "90 ~ 120" 或 "阴性为正常"。</summary>
    [NotMapped]
    public string NormalRangeText
    {
        get
        {
            if (Type == MetricType.Boolean)
            {
                return "阴性为正常";
            }

            if (Type == MetricType.Categorical)
            {
                var categories = Categories;
                var normalLabels = categories.Where(c => !c.IsAbnormal).Select(c => c.Label).ToList();

                return normalLabels.Count switch
                {
                    0 => "所有档位均为异常",
                    _ when normalLabels.Count == categories.Count => "所有档位均为正常",
                    _ => $"正常：{string.Join(" / ", normalLabels)}"
                };
            }

            if (!HasPrimaryRange && !HasSecondaryRange)
            {
                return "未设置";
            }

            static string Describe(double? min, double? max)
            {
                if (min.HasValue && max.HasValue) return $"{min:0.##} ~ {max:0.##}";
                if (min.HasValue) return $"≥ {min:0.##}";
                if (max.HasValue) return $"≤ {max:0.##}";
                return "未设置";
            }

            if (Type == MetricType.DualNumeric && HasSecondaryRange)
            {
                return $"{Describe(MinNormal, MaxNormal)} / {Describe(MinNormal2, MaxNormal2)}";
            }

            return Describe(MinNormal, MaxNormal);
        }
    }

    /// <summary>是否已配置正常参考标准。</summary>
    [NotMapped]
    public bool HasNormalRange => NormalRangeText != "未设置";

    /// <summary>带前缀的完整正常范围说明（避免定性指标出现"正常范围 正常：-"重复文案）。</summary>
    [NotMapped]
    public string NormalRangeDisplayText
    {
        get
        {
            if (Type == MetricType.Boolean)
            {
                return "正常标准：阴性 (-)";
            }

            if (Type == MetricType.Categorical)
            {
                return NormalRangeText;
            }

            return HasNormalRange ? $"正常范围：{NormalRangeText}" : "未设置正常范围";
        }
    }

    /// <summary>按档位名称查找档位定义。</summary>
    public MetricCategory? FindCategory(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        return Categories.FirstOrDefault(c => string.Equals(c.Label, label, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>按档位序号查找档位定义。</summary>
    public MetricCategory? FindCategoryByLevel(int level) =>
        Categories.FirstOrDefault(c => c.Level == level);

    public HealthMetric Clone() => (HealthMetric)MemberwiseClone();
}
