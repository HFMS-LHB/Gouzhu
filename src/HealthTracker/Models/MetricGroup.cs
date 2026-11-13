using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HealthTracker.Models;

/// <summary>
/// 指标分类（按医院常见检验分类：尿常规、血常规、肾功能…）。
/// </summary>
[Table("MetricGroups")]
public class MetricGroup
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>分类名称，如 "尿常规"。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>排序序号（升序）。</summary>
    public int SortOrder { get; set; }

    /// <summary>是否系统内置分类（内置分类不可删除，仅用于展示顺序）。</summary>
    public bool IsBuiltIn { get; set; }
}
