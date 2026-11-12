namespace HealthTracker.Models;

/// <summary>
/// 健康指标的数据类型。
/// </summary>
public enum MetricType
{
    /// <summary>单数值型（如：体重 52kg、肌酐 68.1）。</summary>
    SingleNumeric = 0,

    /// <summary>双数值型（如：血压 112/78）。</summary>
    DualNumeric = 1,

    /// <summary>阴阳性（如：尿蛋白定性 阴性/阳性）。</summary>
    Boolean = 2,

    /// <summary>定性 / 多分类（如：尿蛋白 -、±、1+、2+、3+、4+）。</summary>
    Categorical = 3
}
