using HealthTracker.Helpers;
using HealthTracker.Models;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>
/// 仪表盘 / 指标列表中的指标卡片展示模型（纯展示，不含数据访问）。
/// </summary>
public sealed class MetricCardViewModel
{
    public MetricCardViewModel(HealthMetric metric, MetricRecord? latestRecord, AbnormalityResult abnormality, IMetricEvaluationService evaluator)
    {
        Metric = metric;
        LatestRecord = latestRecord;
        Abnormality = abnormality;

        IsDual = metric.Type == MetricType.DualNumeric;
        IsBoolean = metric.Type == MetricType.Boolean;
        IsSingle = metric.Type == MetricType.SingleNumeric;

        PrimaryText = latestRecord is null
            ? "--"
            : metric.Type switch
            {
                MetricType.Boolean => latestRecord.IsPositive switch
                {
                    true => "阳性",
                    false => "阴性",
                    _ => "--"
                },
                _ => evaluator.FormatValue(latestRecord.Value1)
            };

        SecondaryText = latestRecord is null ? "--" : evaluator.FormatValue(latestRecord.Value2);

        AccentColor = ColorHelper.FromHex(metric.ColorHex);
        AccentSoftColor = AccentColor.WithAlpha(0.12f);

        TimeText = latestRecord is null
            ? "暂无记录"
            : latestRecord.RecordTime.Date == DateTime.Today
                ? $"今天 {latestRecord.RecordTime:HH:mm}"
                : $"{latestRecord.RecordTime:yyyy-MM-dd HH:mm}";
    }

    public HealthMetric Metric { get; }

    public MetricRecord? LatestRecord { get; }

    public AbnormalityResult Abnormality { get; }

    public string Name => Metric.Name;

    public string Unit => Metric.Unit;

    /// <summary>单位显示文本（无单位时显示占位符）。</summary>
    public string UnitDisplay => string.IsNullOrWhiteSpace(Metric.Unit) ? "—" : Metric.Unit;

    public string PrimaryLabel => Metric.PrimaryLabel;

    public string SecondaryLabel => Metric.SecondaryLabel;

    public bool IsDual { get; }

    public bool IsBoolean { get; }

    public bool IsSingle { get; }

    public bool HasRecord => LatestRecord is not null;

    public string PrimaryText { get; }

    public string SecondaryText { get; }

    public string TimeText { get; }

    public bool IsPrimaryAbnormal => Abnormality.IsPrimaryAbnormal;

    public bool IsSecondaryAbnormal => Abnormality.IsSecondaryAbnormal;

    public bool ShowArrow => Abnormality.IsAbnormal;

    public string ArrowGlyph => Abnormality.ArrowGlyph;

    public string NormalRangeText => Metric.NormalRangeText;

    /// <summary>该指标已记录的条数（指标管理页展示用）。</summary>
    public int RecordCount { get; set; }

    public Color AccentColor { get; }

    public Color AccentSoftColor { get; }

    public string TypeName => Metric.Type switch
    {
        MetricType.SingleNumeric => "单数值",
        MetricType.DualNumeric => "双数值",
        _ => "阴阳性"
    };
}
