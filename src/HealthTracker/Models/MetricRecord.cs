using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HealthTracker.Models;

/// <summary>
/// 指标记录实体（用户日常打卡数据）。对应数据库表 MetricRecords。
/// </summary>
[Table("MetricRecords")]
public class MetricRecord
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>外键：所属健康指标。</summary>
    public string MetricId { get; set; } = string.Empty;

    /// <summary>记录时间（本地时间）。</summary>
    public DateTime RecordTime { get; set; } = DateTime.Now;

    /// <summary>单数值，或双数值指标的收缩压。</summary>
    public double? Value1 { get; set; }

    /// <summary>双数值指标的舒张压。</summary>
    public double? Value2 { get; set; }

    /// <summary>true：阳性(+)；false：阴性(-)；null：未填写。</summary>
    public bool? IsPositive { get; set; }

    /// <summary>定性 / 多分类指标选中的档位名称（如 "2+"、"弱阳性"）。</summary>
    public string? CategoryValue { get; set; }

    /// <summary>备注。</summary>
    public string? Note { get; set; }
}
