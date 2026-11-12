using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HealthTracker.Models;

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

    /// <summary>仪表盘中的排序序号（升序）。</summary>
    public int SortOrder { get; set; }

    /// <summary>第一个数值的显示名（单数值型也复用该名称）。</summary>
    [NotMapped]
    public string PrimaryLabel =>
        string.IsNullOrWhiteSpace(Value1Label)
            ? (Type == MetricType.Boolean ? "结果" : "数值")
            : Value1Label!;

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

    /// <summary>正常范围的可读文本，如 "90 ~ 120"。</summary>
    [NotMapped]
    public string NormalRangeText
    {
        get
        {
            if (Type == MetricType.Boolean)
            {
                return "阴性为正常";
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

    public HealthMetric Clone() => (HealthMetric)MemberwiseClone();
}
