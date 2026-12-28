using Gouzhu.Helpers;
using Gouzhu.Models;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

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
        IsCategorical = metric.Type == MetricType.Categorical;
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
                MetricType.Categorical => string.IsNullOrWhiteSpace(latestRecord.CategoryValue)
                    ? "--"
                    : latestRecord.CategoryValue!,
                _ => evaluator.FormatValue(latestRecord.Value1)
            };

        SecondaryText = latestRecord is null ? "--" : evaluator.FormatValue(latestRecord.Value2);

        AccentColor = ColorHelper.FromHex(metric.ColorHex);
        AccentSoftColor = AccentColor.WithAlpha(0.14f);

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

    public bool IsCategorical { get; }

    public bool IsSingle { get; }

    public bool HasRecord => LatestRecord is not null;

    public string PrimaryText { get; }

    public string SecondaryText { get; }

    public string TimeText { get; }

    /// <summary>卡片底部一行：记录时间 + 正常范围。</summary>
    public string FooterText => Metric.HasNormalRange
        ? $"{TimeText} · {NormalRangeText}"
        : TimeText;

    /// <summary>主值是否异常（数值超标 / 阳性 / 异常档位）。</summary>
    public bool IsPrimaryAbnormal =>
        Abnormality.IsPrimaryAbnormal || Abnormality.BooleanAbnormal || Abnormality.CategoryAbnormal;

    public bool IsSecondaryAbnormal => Abnormality.IsSecondaryAbnormal;

    public bool IsAbnormal => Abnormality.IsAbnormal;

    public bool ShowArrow => Abnormality.IsAbnormal;

    public string ArrowGlyph => Abnormality.ArrowGlyph;

    public string PrimaryArrowGlyph => Abnormality.PrimaryArrowGlyph;

    public string SecondaryArrowGlyph => Abnormality.SecondaryArrowGlyph;

    public string StatusLabel => Abnormality.StatusLabel;

    public string NormalRangeText => Metric.NormalRangeText;

    public string NormalRangeDisplayText => Metric.NormalRangeDisplayText;

    public Color AccentColor { get; }

    public Color AccentSoftColor { get; }

    /// <summary>该指标已记录的条数（指标管理页展示用）。</summary>
    public int RecordCount { get; set; }

    /// <summary>是否已在健康管理页展示（关注）。</summary>
    public bool IsFollowed => Metric.IsFollowed;

    /// <summary>关注状态徽标文本。</summary>
    public string FollowBadge => IsFollowed ? "★ 已关注" : "☆ 关注";

    public string TypeName => Metric.Type switch
    {
        MetricType.SingleNumeric => "单数值",
        MetricType.DualNumeric => "双数值",
        MetricType.Categorical => "定性",
        _ => "阴阳性"
    };
}
