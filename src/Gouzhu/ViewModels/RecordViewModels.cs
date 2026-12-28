using Gouzhu.Models;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>图表图例项。</summary>
public sealed class LegendItemViewModel
{
    public LegendItemViewModel(string name, Color color)
    {
        Name = name;
        Color = color;
    }

    public string Name { get; }

    public Color Color { get; }
}

/// <summary>时间轴中的一条记录（双数值分别标注异常与方向箭头，并支持编辑与删除）。</summary>
public sealed class RecordItemViewModel
{
    public RecordItemViewModel(MetricRecord record, HealthMetric metric, IMetricEvaluationService evaluator)
    {
        Record = record;
        TimeText = record.RecordTime.ToString("HH:mm");
        Note = record.Note ?? string.Empty;
        IsDual = metric.Type == MetricType.DualNumeric;

        var abnormality = evaluator.CheckAbnormal(record, metric);
        IsAbnormal = abnormality.IsAbnormal;
        IsPrimaryAbnormal = abnormality.IsPrimaryAbnormal || abnormality.BooleanAbnormal || abnormality.CategoryAbnormal;
        IsSecondaryAbnormal = abnormality.IsSecondaryAbnormal;
        PrimaryArrowGlyph = abnormality.PrimaryArrowGlyph;
        SecondaryArrowGlyph = abnormality.SecondaryArrowGlyph;
        StatusLabel = abnormality.StatusLabel;

        var unit = FormatUnit(metric, " ");

        if (IsDual)
        {
            PrimaryLineText = $"{metric.PrimaryLabel} {evaluator.FormatValue(record.Value1)}{unit}";
            SecondaryLineText = $"{metric.SecondaryLabel} {evaluator.FormatValue(record.Value2)}{unit}";
            ValueText = $"{PrimaryLineText}\n{SecondaryLineText}";
        }
        else
        {
            PrimaryLineText = metric.Type switch
            {
                MetricType.Boolean => record.IsPositive switch
                {
                    true => "阳性 (+)",
                    false => "阴性 (-)",
                    _ => "--"
                },
                MetricType.Categorical => string.IsNullOrWhiteSpace(record.CategoryValue) ? "--" : record.CategoryValue!,
                _ => $"{evaluator.FormatValue(record.Value1)}{unit}"
            };

            SecondaryLineText = string.Empty;
            ValueText = PrimaryLineText;
        }
    }

    private static string FormatUnit(HealthMetric metric, string separator) =>
        string.IsNullOrWhiteSpace(metric.Unit) ? string.Empty : separator + metric.Unit;

    public MetricRecord Record { get; }

    public string TimeText { get; }

    public bool IsDual { get; }

    public string ValueText { get; }

    public string PrimaryLineText { get; }

    public string SecondaryLineText { get; }

    public bool IsAbnormal { get; }

    public bool IsPrimaryAbnormal { get; }

    public bool IsSecondaryAbnormal { get; }

    public string PrimaryArrowGlyph { get; }

    public string SecondaryArrowGlyph { get; }

    public string StatusLabel { get; }

    public string Note { get; }

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

/// <summary>按日期分组的时间轴分组。</summary>
public sealed class RecordDayGroupViewModel : List<RecordItemViewModel>
{
    public RecordDayGroupViewModel(DateTime date, IEnumerable<RecordItemViewModel> items) : base(items)
    {
        Date = date;
    }

    public DateTime Date { get; }

    public string DateText => Date.ToString("yyyy-MM-dd");

    public string WeekdayText =>
        Date.ToString("dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
}
