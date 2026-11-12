using HealthTracker.Models;

namespace HealthTracker.Services;

/// <summary>
/// 指标异常判断。核心规则：双数值指标中只要有一个数值超出正常范围，即视为异常。
/// </summary>
public interface IMetricEvaluationService
{
    /// <summary>
    /// 判断一条记录相对于指标正常参考范围是否异常。
    /// </summary>
    AbnormalityResult CheckAbnormal(MetricRecord record, HealthMetric metric);

    /// <summary>格式化数值用于展示（省略多余小数位）。</summary>
    string FormatValue(double? value);

    /// <summary>格式化一条记录的数值展示文本。</summary>
    string FormatRecordValue(MetricRecord record, HealthMetric metric);
}

public class MetricEvaluationService : IMetricEvaluationService
{
    /// <inheritdoc />
    public AbnormalityResult CheckAbnormal(MetricRecord record, HealthMetric metric)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(metric);

        if (metric.Type == MetricType.Boolean)
        {
            return new AbnormalityResult
            {
                // 阴性为正常，阳性视为异常（如尿蛋白阳性）。
                BooleanAbnormal = record.IsPositive == true
            };
        }

        if (metric.Type == MetricType.Categorical)
        {
            // 定性 / 多分类：档位自身带"是否异常"标记（例如 1+ 及以上为异常）。
            var category = metric.FindCategory(record.CategoryValue);
            return new AbnormalityResult
            {
                CategoryAbnormal = category?.IsAbnormal == true
            };
        }

        var primary = Evaluate(record.Value1, metric.MinNormal, metric.MaxNormal);

        var hasSecond = metric.Type == MetricType.DualNumeric;
        var secondary = hasSecond
            ? Evaluate(record.Value2, metric.MinNormal2, metric.MaxNormal2)
            : AbnormalDirection.None;

        return new AbnormalityResult
        {
            HasSecondValue = hasSecond,
            PrimaryDirection = primary,
            SecondaryDirection = secondary
        };
    }

    /// <summary>
    /// 单值校验：超出 [min, max] 判为异常，范围端点为 null 表示该侧不限。
    /// 未填写的数值不参与判断。
    /// </summary>
    private static AbnormalDirection Evaluate(double? value, double? min, double? max)
    {
        if (value is null)
        {
            return AbnormalDirection.None;
        }

        if (max.HasValue && value.Value > max.Value)
        {
            return AbnormalDirection.High;
        }

        if (min.HasValue && value.Value < min.Value)
        {
            return AbnormalDirection.Low;
        }

        return AbnormalDirection.None;
    }

    public string FormatValue(double? value) =>
        value.HasValue ? value.Value.ToString("0.##") : "--";

    public string FormatRecordValue(MetricRecord record, HealthMetric metric) => metric.Type switch
    {
        MetricType.DualNumeric => $"{FormatValue(record.Value1)} / {FormatValue(record.Value2)}",
        MetricType.Boolean => record.IsPositive switch
        {
            true => "阳性 (+)",
            false => "阴性 (-)",
            _ => "--"
        },
        MetricType.Categorical => string.IsNullOrWhiteSpace(record.CategoryValue) ? "--" : record.CategoryValue!,
        _ => FormatValue(record.Value1)
    };
}
