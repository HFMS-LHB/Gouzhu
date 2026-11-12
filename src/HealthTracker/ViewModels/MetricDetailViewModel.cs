using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Models;
using HealthTracker.Services;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace HealthTracker.ViewModels;

/// <summary>
/// 指标详情：最新数据 + 趋势折线图 + 历史记录时间轴。
/// </summary>
public partial class MetricDetailViewModel : ObservableObject
{
    private static readonly SKColor AxisLabelColor = new(138, 143, 160);
    private static readonly SKColor AxisSeparatorColor = new(138, 143, 160, 45);
    private static readonly Color SecondarySeriesColor = Color.FromArgb("#38B77A");
    private static readonly SKColor SecondarySeriesSkColor = new(0x38, 0xB7, 0x7A);

    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    private HealthMetric? _metric;
    private string _metricId = string.Empty;
    private bool _chartBuilt;

    public MetricDetailViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator,
        IDialogService dialogService)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;
        _dialogService = dialogService;

        FromDate = DateTime.Today.AddDays(-90);
        ToDate = DateTime.Today;
    }

    public ObservableCollection<RecordDayGroupViewModel> RecordGroups { get; } = new();

    public ObservableCollection<DateTimePoint> PrimaryPoints { get; } = new();

    public ObservableCollection<DateTimePoint> SecondaryPoints { get; } = new();

    public ObservableCollection<LegendItemViewModel> LegendItems { get; } = new();

    [ObservableProperty]
    private string _title = "指标详情";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _hasRecords;

    [ObservableProperty]
    private bool _isEmptyRecords = true;

    [ObservableProperty]
    private string _primaryValueText = "--";

    [ObservableProperty]
    private string _secondaryValueText = "--";

    [ObservableProperty]
    private string _primaryCaption = "数值";

    [ObservableProperty]
    private string _secondaryCaption = "数值2";

    [ObservableProperty]
    private string _unitText = string.Empty;

    [ObservableProperty]
    private string _latestTimeText = "暂无记录";

    [ObservableProperty]
    private bool _isDual;

    [ObservableProperty]
    private bool _isBoolean;

    [ObservableProperty]
    private bool _showSecondary;

    [ObservableProperty]
    private bool _isAbnormal;

    [ObservableProperty]
    private bool _isPrimaryAbnormal;

    [ObservableProperty]
    private bool _isSecondaryAbnormal;

    [ObservableProperty]
    private string _arrowGlyph = string.Empty;

    [ObservableProperty]
    private Color _accentColor = Color.FromArgb("#6C4FC4");

    [ObservableProperty]
    private Color _secondaryAccentColor = SecondarySeriesColor;

    [ObservableProperty]
    private Color _accentSoftColor = Color.FromArgb("#EFEBFA");

    [ObservableProperty]
    private string _normalRangeText = "未设置";

    [ObservableProperty]
    private string _chartTitle = "趋势";

    [ObservableProperty]
    private string _chartAxisTitle = string.Empty;

    [ObservableProperty]
    private string _chartHint = string.Empty;

    [ObservableProperty]
    private DateTime _fromDate;

    [ObservableProperty]
    private DateTime _toDate;

    [ObservableProperty]
    private string _recordCountText = "共 0 条记录";

    [ObservableProperty]
    private string _recordButtonText = "记录数据";

    [ObservableProperty]
    private ISeries[] _series = Array.Empty<ISeries>();

    [ObservableProperty]
    private Axis[] _xAxes = Array.Empty<Axis>();

    [ObservableProperty]
    private Axis[] _yAxes = Array.Empty<Axis>();

    /// <summary>导航进入时初始化（由 Navigator 调用）。</summary>
    public async Task InitializeAsync(string metricId)
    {
        _metricId = metricId;
        var metric = await _metricService.GetMetricAsync(metricId).ConfigureAwait(true);

        if (metric is null)
        {
            Title = "指标不存在";
            return;
        }

        _metric = metric;
        Title = metric.Name;
        RecordButtonText = $"记录{metric.Name}";
        PrimaryCaption = metric.PrimaryLabel;
        SecondaryCaption = metric.SecondaryLabel;
        UnitText = metric.Unit;
        IsDual = metric.Type == MetricType.DualNumeric;
        IsBoolean = metric.Type == MetricType.Boolean;
        ShowSecondary = IsDual;
        NormalRangeText = metric.NormalRangeText;
        ChartTitle = $"{metric.Name}趋势";
        ChartAxisTitle = metric.Type == MetricType.Boolean
            ? string.Empty
            : string.IsNullOrWhiteSpace(metric.Unit) ? metric.Name : $"{metric.Name}({metric.Unit})";
        ChartHint = metric.Type == MetricType.Boolean ? "0 = 阴性　1 = 阳性" : string.Empty;

        AccentColor = Helpers.ColorHelper.FromHex(metric.ColorHex);
        AccentSoftColor = AccentColor.WithAlpha(0.12f);

        BuildLegend(metric);

        FromDate = DateTime.Today.AddDays(-90);
        ToDate = DateTime.Today;

        await LoadDataAsync().ConfigureAwait(true);
    }

    /// <summary>页面重新显示时刷新（例如刚新增了一条记录）。</summary>
    public Task OnAppearingAsync() =>
        string.IsNullOrEmpty(_metricId) || _metric is null ? Task.CompletedTask : LoadDataAsync();

    private void BuildLegend(HealthMetric metric)
    {
        LegendItems.Clear();

        switch (metric.Type)
        {
            case MetricType.DualNumeric:
                LegendItems.Add(new LegendItemViewModel(metric.PrimaryLabel, AccentColor));
                LegendItems.Add(new LegendItemViewModel(metric.SecondaryLabel, SecondarySeriesColor));
                break;
            case MetricType.Boolean:
                LegendItems.Add(new LegendItemViewModel(metric.Name, AccentColor));
                break;
            default:
                LegendItems.Add(new LegendItemViewModel(metric.Name, AccentColor));
                break;
        }
    }

    private async Task LoadDataAsync()
    {
        if (_metric is null || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var metric = _metric;
            var from = FromDate.Date;
            var to = ToDate.Date.AddDays(1).AddTicks(-1);

            if (from > to)
            {
                (from, to) = (to, from);
            }

            var records = await _metricService.GetRecordsAsync(metric.Id, from, to).ConfigureAwait(true);
            var latest = await _metricService.GetLatestRecordAsync(metric.Id).ConfigureAwait(true);

            UpdateSummary(metric, latest);
            UpdateChartData(metric, records);
            UpdateTimeline(metric, records);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateSummary(HealthMetric metric, MetricRecord? latest)
    {
        if (latest is null)
        {
            PrimaryValueText = "--";
            SecondaryValueText = "--";
            LatestTimeText = "暂无记录";
            IsAbnormal = false;
            IsPrimaryAbnormal = false;
            IsSecondaryAbnormal = false;
            ArrowGlyph = string.Empty;
            return;
        }

        var abnormality = _evaluator.CheckAbnormal(latest, metric);

        PrimaryValueText = metric.Type == MetricType.Boolean
            ? latest.IsPositive switch
            {
                true => "阳性",
                false => "阴性",
                _ => "--"
            }
            : _evaluator.FormatValue(latest.Value1);

        SecondaryValueText = _evaluator.FormatValue(latest.Value2);

        LatestTimeText = latest.RecordTime.Date == DateTime.Today
            ? $"今天 {latest.RecordTime:HH:mm}"
            : latest.RecordTime.ToString("yyyy-MM-dd HH:mm");

        IsDual = metric.Type == MetricType.DualNumeric;
        ShowSecondary = IsDual;
        IsAbnormal = abnormality.IsAbnormal;
        IsPrimaryAbnormal = abnormality.IsPrimaryAbnormal;
        IsSecondaryAbnormal = abnormality.IsSecondaryAbnormal;
        ArrowGlyph = abnormality.ArrowGlyph;
    }

    /// <summary>
    /// 只更新图表数据点。Series / Axes 只在首次加载时构建一次：
    /// 反复重建 ISeries 会让 LiveCharts 的系列与已绑定的 ObservableCollection 失去同步，导致曲线不再刷新。
    /// </summary>
    private void UpdateChartData(HealthMetric metric, IReadOnlyList<MetricRecord> records)
    {
        PrimaryPoints.Clear();
        SecondaryPoints.Clear();

        foreach (var record in records.OrderBy(r => r.RecordTime))
        {
            if (metric.Type == MetricType.Boolean)
            {
                if (record.IsPositive.HasValue)
                {
                    PrimaryPoints.Add(new DateTimePoint(record.RecordTime, record.IsPositive.Value ? 1 : 0));
                }

                continue;
            }

            if (record.Value1.HasValue)
            {
                PrimaryPoints.Add(new DateTimePoint(record.RecordTime, record.Value1.Value));
            }

            if (metric.Type == MetricType.DualNumeric && record.Value2.HasValue)
            {
                SecondaryPoints.Add(new DateTimePoint(record.RecordTime, record.Value2.Value));
            }
        }

        if (!_chartBuilt)
        {
            BuildChart(metric);
            _chartBuilt = true;
        }
    }

    private void BuildChart(HealthMetric metric)
    {
        var accentSk = new SKColor(
            (byte)(AccentColor.Red * 255),
            (byte)(AccentColor.Green * 255),
            (byte)(AccentColor.Blue * 255));

        var series = new List<ISeries>
        {
            CreateLineSeries(
                metric.Type == MetricType.DualNumeric ? metric.PrimaryLabel : metric.Name,
                PrimaryPoints,
                accentSk,
                metric.Type == MetricType.Boolean)
        };

        if (metric.Type == MetricType.DualNumeric)
        {
            series.Add(CreateLineSeries(metric.SecondaryLabel, SecondaryPoints, SecondarySeriesSkColor, false));
        }

        Series = series.ToArray();

        XAxes = new[]
        {
            new Axis
            {
                Labeler = value =>
                {
                    var ticks = (long)value;
                    return ticks <= 0 ? string.Empty : new DateTime(ticks).ToString("MM-dd");
                },
                UnitWidth = TimeSpan.FromDays(1).Ticks,
                MinStep = TimeSpan.FromDays(1).Ticks,
                LabelsPaint = new SolidColorPaint(AxisLabelColor),
                SeparatorsPaint = new SolidColorPaint(AxisSeparatorColor) { StrokeThickness = 1 },
                TextSize = 11,
                Padding = new LiveChartsCore.Drawing.Padding(0, 6, 0, 0)
            }
        };

        YAxes = new[]
        {
            metric.Type == MetricType.Boolean
                ? new Axis
                {
                    MinLimit = -0.2,
                    MaxLimit = 1.2,
                    MinStep = 1,
                    Labeler = value => value >= 0.5 ? "1" : "0",
                    LabelsPaint = new SolidColorPaint(AxisLabelColor),
                    SeparatorsPaint = new SolidColorPaint(AxisSeparatorColor) { StrokeThickness = 1 },
                    TextSize = 11
                }
                : new Axis
                {
                    Labeler = value => value.ToString("0.##"),
                    LabelsPaint = new SolidColorPaint(AxisLabelColor),
                    SeparatorsPaint = new SolidColorPaint(AxisSeparatorColor) { StrokeThickness = 1 },
                    TextSize = 11
                }
        };
    }

    private static LineSeries<DateTimePoint> CreateLineSeries(
        string name,
        ObservableCollection<DateTimePoint> points,
        SKColor color,
        bool isStepLine)
    {
        return new LineSeries<DateTimePoint>
        {
            Name = name,
            Values = points,
            Stroke = new SolidColorPaint(color, isStepLine ? 2.5f : 2.6f),
            Fill = null,
            GeometrySize = isStepLine ? 6 : 7,
            GeometryStroke = new SolidColorPaint(color, 2),
            GeometryFill = new SolidColorPaint(SKColors.White),
            LineSmoothness = isStepLine ? 0 : 0.35,
            EnableNullSplitting = true
        };
    }

    private void UpdateTimeline(HealthMetric metric, IReadOnlyList<MetricRecord> records)
    {
        RecordGroups.Clear();

        foreach (var group in records
                     .OrderByDescending(r => r.RecordTime)
                     .GroupBy(r => r.RecordTime.Date))
        {
            var items = group
                .OrderByDescending(r => r.RecordTime)
                .Select(r => new RecordItemViewModel(r, metric, _evaluator));

            RecordGroups.Add(new RecordDayGroupViewModel(group.Key, items));
        }

        HasRecords = records.Count > 0;
        IsEmptyRecords = records.Count == 0;
        RecordCountText = $"共 {records.Count} 条记录";
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadDataAsync();

    [RelayCommand]
    private async Task AddRecordAsync()
    {
        if (_metric is null)
        {
            return;
        }

        await _navigator.GoToRecordEntryAsync(_metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task EditMetricAsync()
    {
        if (_metric is null)
        {
            return;
        }

        await _navigator.GoToMetricEditorAsync(_metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteMetricAsync()
    {
        if (_metric is null)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("删除指标", $"确定删除「{_metric.Name}」及其所有记录吗？此操作不可恢复。", "删除", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        await _metricService.DeleteMetricAsync(_metric.Id).ConfigureAwait(true);
        await _navigator.GoBackAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteRecordAsync(RecordItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("删除记录", $"确定删除 {item.Record.RecordTime:yyyy-MM-dd HH:mm} 的这条记录吗？", "删除", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        await _metricService.DeleteRecordAsync(item.Record.Id).ConfigureAwait(true);
        await LoadDataAsync().ConfigureAwait(true);
    }
}
