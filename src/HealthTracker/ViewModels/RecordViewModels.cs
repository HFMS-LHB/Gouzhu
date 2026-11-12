using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Models;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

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

/// <summary>时间轴中的一条记录。</summary>
public sealed class RecordItemViewModel
{
    public RecordItemViewModel(MetricRecord record, HealthMetric metric, IMetricEvaluationService evaluator)
    {
        Record = record;
        TimeText = record.RecordTime.ToString("HH:mm");
        Note = record.Note ?? string.Empty;

        var abnormality = evaluator.CheckAbnormal(record, metric);
        IsAbnormal = abnormality.IsAbnormal;

        ValueText = metric.Type switch
        {
            MetricType.DualNumeric =>
                $"{metric.PrimaryLabel} {evaluator.FormatValue(record.Value1)}{FormatUnit(metric, " ")}\n" +
                $"{metric.SecondaryLabel} {evaluator.FormatValue(record.Value2)}{FormatUnit(metric, " ")}",
            MetricType.Boolean => record.IsPositive switch
            {
                true => "阳性 (+)",
                false => "阴性 (-)",
                _ => "--"
            },
            MetricType.Categorical => string.IsNullOrWhiteSpace(record.CategoryValue) ? "--" : record.CategoryValue!,
            _ => $"{evaluator.FormatValue(record.Value1)}{FormatUnit(metric, " ")}"
        };
    }

    private static string FormatUnit(HealthMetric metric, string separator) =>
        string.IsNullOrWhiteSpace(metric.Unit) ? string.Empty : separator + metric.Unit;

    public MetricRecord Record { get; }

    public string TimeText { get; }

    public string ValueText { get; }

    public bool IsAbnormal { get; }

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
