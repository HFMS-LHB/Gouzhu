using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Models;
using Gouzhu.Services;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using SkiaSharp;

namespace Gouzhu.ViewModels;

/// <summary>
/// 指标详情：最新数据 + 带正常区间参考带的趋势折线图 + 快捷时间筛选 + 可编辑/可筛选历史时间轴。
/// </summary>
public partial class MetricDetailViewModel : ObservableObject
{
    private static readonly Color SecondarySeriesColor = Color.FromArgb("#16A34A");
    private static readonly SKColor SecondarySeriesSkColor = new(0x16, 0xA3, 0x4A);

    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;
    private readonly IThemeService _themeService;

    private HealthMetric? _metric;
    private string _metricId = string.Empty;
    private bool _chartBuilt;
    private string _chartSignature = string.Empty;
    private bool _suppressDateReload;
    private IReadOnlyList<MetricRecord> _timelineRecords = Array.Empty<MetricRecord>();

    /// <summary>折叠状态下默认展示的记录条数。</summary>
    private const int CollapsedRecordLimit = 6;

    public MetricDetailViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator,
        IDialogService dialogService,
        IThemeService themeService)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;
        _dialogService = dialogService;
        _themeService = themeService;

        _suppressDateReload = true;
        FromDate = DateTime.Today.AddDays(-90);
        ToDate = DateTime.Today;
        _suppressDateReload = false;

        // 提示框由 Skia 绘制，需要显式指定支持中文的字体族，否则系列名会显示成方块
        TooltipTextPaint = new SolidColorPaint(SKColors.White)
        {
            FontFamily = Helpers.ChartFonts.CjkFamilyName
        };
        TooltipBackgroundPaint = new SolidColorPaint(new SKColor(26, 29, 43, 240));
    }

    /// <summary>图表提示框文字画笔（含中文字体）。</summary>
    public LiveChartsCore.Painting.Paint TooltipTextPaint { get; }

    /// <summary>图表提示框背景画笔。</summary>
    public LiveChartsCore.Painting.Paint TooltipBackgroundPaint { get; }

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
    private bool _hasLatestRecord;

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
    private bool _isCategorical;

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
    private string _primaryArrowGlyph = string.Empty;

    [ObservableProperty]
    private string _secondaryArrowGlyph = string.Empty;

    [ObservableProperty]
    private string _latestStatusLabel = string.Empty;

    [ObservableProperty]
    private Color _accentColor = Color.FromArgb("#6C4FC4");

    [ObservableProperty]
    private Color _secondaryAccentColor = SecondarySeriesColor;

    [ObservableProperty]
    private Color _accentSoftColor = Color.FromArgb("#EFEBFB");

    [ObservableProperty]
    private string _normalRangeDisplayText = "未设置正常范围";

    [ObservableProperty]
    private string _chartTitle = "趋势";

    [ObservableProperty]
    private string _chartAxisTitle = string.Empty;

    [ObservableProperty]
    private bool _showChartAxisTitle;

    [ObservableProperty]
    private string _chartHint = string.Empty;

    [ObservableProperty]
    private bool _showChartHint;

    [ObservableProperty]
    private DateTime _fromDate;

    [ObservableProperty]
    private DateTime _toDate;

    [ObservableProperty]
    private string _selectedRangeKey = "90d";

    [ObservableProperty]
    private bool _isCustomRange;

    [ObservableProperty]
    private string _recordCountText = "共 0 条记录";

    [ObservableProperty]
    private string _recordButtonText = "记录数据";

    [ObservableProperty]
    private bool _isHistoryExpanded;

    [ObservableProperty]
    private string _historyToggleText = "展开全部";

    [ObservableProperty]
    private bool _showHistoryToggle;

    [ObservableProperty]
    private bool _canCollapseAtBottom;

    [ObservableProperty]
    private bool _filterAbnormalHistory;

    [ObservableProperty]
    private bool _hasAbnormalInRange;

    [ObservableProperty]
    private string _abnormalFilterText = "仅看异常";

    [ObservableProperty]
    private ISeries[] _series = Array.Empty<ISeries>();

    [ObservableProperty]
    private Axis[] _xAxes = Array.Empty<Axis>();

    [ObservableProperty]
    private Axis[] _yAxes = Array.Empty<Axis>();

    [ObservableProperty]
    private RectangularSection[] _sections = Array.Empty<RectangularSection>();

    public bool IsSingleOrDiscrete => !IsDual;

    public bool IsRange7D => SelectedRangeKey == "7d";
    public bool IsRange30D => SelectedRangeKey == "30d";
    public bool IsRange90D => SelectedRangeKey == "90d";
    public bool IsRange1Y => SelectedRangeKey == "1y";
    public bool IsRangeAll => SelectedRangeKey == "all";
    public bool IsRangeCustom => SelectedRangeKey == "custom";

    partial void OnIsDualChanged(bool value) => OnPropertyChanged(nameof(IsSingleOrDiscrete));

    partial void OnSelectedRangeKeyChanged(string value)
    {
        IsCustomRange = value == "custom";
        OnPropertyChanged(nameof(IsRange7D));
        OnPropertyChanged(nameof(IsRange30D));
        OnPropertyChanged(nameof(IsRange90D));
        OnPropertyChanged(nameof(IsRange1Y));
        OnPropertyChanged(nameof(IsRangeAll));
        OnPropertyChanged(nameof(IsRangeCustom));
    }

    partial void OnFromDateChanged(DateTime value)
    {
        if (!_suppressDateReload && _metric is not null)
        {
            _ = LoadDataAsync();
        }
    }

    partial void OnToDateChanged(DateTime value)
    {
        if (!_suppressDateReload && _metric is not null)
        {
            _ = LoadDataAsync();
        }
    }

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
        IsHistoryExpanded = false;
        FilterAbnormalHistory = false;
        ApplyMetricDisplay(metric);

        _suppressDateReload = true;
        SelectedRangeKey = "90d";
        FromDate = DateTime.Today.AddDays(-90);
        ToDate = DateTime.Today;
        _suppressDateReload = false;

        await LoadDataAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// 页面重新显示时刷新：重新读取指标定义（可能在编辑页改过正常范围/颜色/类型/档位），再刷新数据。
    /// </summary>
    public async Task OnAppearingAsync()
    {
        if (string.IsNullOrEmpty(_metricId) || _metric is null)
        {
            return;
        }

        var refreshed = await _metricService.GetMetricAsync(_metricId).ConfigureAwait(true);
        if (refreshed is not null)
        {
            _metric = refreshed;
            ApplyMetricDisplay(refreshed);
        }

        await LoadDataAsync().ConfigureAwait(true);
    }

    private void ApplyMetricDisplay(HealthMetric metric)
    {
        Title = metric.Name;
        RecordButtonText = $"记录{metric.Name}";
        PrimaryCaption = metric.PrimaryLabel;
        SecondaryCaption = metric.SecondaryLabel;
        UnitText = metric.Unit;
        IsDual = metric.Type == MetricType.DualNumeric;
        IsBoolean = metric.Type == MetricType.Boolean;
        IsCategorical = metric.Type == MetricType.Categorical;
        ShowSecondary = IsDual;
        NormalRangeDisplayText = metric.NormalRangeDisplayText;
        ChartTitle = $"{metric.Name}趋势";

        ChartAxisTitle = metric.Type switch
        {
            MetricType.Boolean or MetricType.Categorical => string.Empty,
            _ => string.IsNullOrWhiteSpace(metric.Unit) ? metric.Name : $"{metric.Name} ({metric.Unit})"
        };
        ShowChartAxisTitle = !string.IsNullOrWhiteSpace(ChartAxisTitle);

        ChartHint = metric.Type switch
        {
            MetricType.Boolean => "0 = 阴性　1 = 阳性",
            MetricType.Categorical => BuildCategoryHint(metric),
            _ => string.Empty
        };
        ShowChartHint = !string.IsNullOrWhiteSpace(ChartHint);

        AccentColor = Helpers.ColorHelper.FromHex(metric.ColorHex);
        AccentSoftColor = AccentColor.WithAlpha(0.14f);

        BuildLegend(metric);
    }

    private static string BuildCategoryHint(HealthMetric metric) =>
        "档位：" + string.Join(" · ", metric.Categories.Select(c => $"{c.Level} {c.Label}"));

    private void BuildLegend(HealthMetric metric)
    {
        LegendItems.Clear();

        switch (metric.Type)
        {
            case MetricType.DualNumeric:
                LegendItems.Add(new LegendItemViewModel(metric.PrimaryLabel, AccentColor));
                LegendItems.Add(new LegendItemViewModel(metric.SecondaryLabel, SecondarySeriesColor));
                break;
            default:
                LegendItems.Add(new LegendItemViewModel(metric.Name, AccentColor));
                break;
        }
    }

    [RelayCommand]
    private async Task SelectTimeRangeAsync(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        SelectedRangeKey = key;

        if (key == "custom")
        {
            return;
        }

        _suppressDateReload = true;
        var today = DateTime.Today;
        ToDate = today;
        FromDate = key switch
        {
            "7d" => today.AddDays(-7),
            "30d" => today.AddDays(-30),
            "90d" => today.AddDays(-90),
            "1y" => today.AddYears(-1),
            _ => today.AddYears(-10)
        };
        _suppressDateReload = false;

        await LoadDataAsync().ConfigureAwait(true);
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
            DateTime? from = null;
            DateTime? to = null;

            if (SelectedRangeKey != "all")
            {
                from = FromDate.Date;
                to = ToDate.Date.AddDays(1).AddTicks(-1);

                if (from > to)
                {
                    (from, to) = (to, from);
                }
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
            HasLatestRecord = false;
            PrimaryValueText = "--";
            SecondaryValueText = "--";
            LatestTimeText = "暂无记录";
            IsAbnormal = false;
            IsPrimaryAbnormal = false;
            IsSecondaryAbnormal = false;
            ArrowGlyph = string.Empty;
            PrimaryArrowGlyph = string.Empty;
            SecondaryArrowGlyph = string.Empty;
            LatestStatusLabel = string.Empty;
            return;
        }

        HasLatestRecord = true;
        var abnormality = _evaluator.CheckAbnormal(latest, metric);

        PrimaryValueText = metric.Type switch
        {
            MetricType.Boolean => latest.IsPositive switch
            {
                true => "阳性",
                false => "阴性",
                _ => "--"
            },
            MetricType.Categorical => string.IsNullOrWhiteSpace(latest.CategoryValue) ? "--" : latest.CategoryValue!,
            _ => _evaluator.FormatValue(latest.Value1)
        };

        SecondaryValueText = _evaluator.FormatValue(latest.Value2);

        LatestTimeText = latest.RecordTime.Date == DateTime.Today
            ? $"今天 {latest.RecordTime:HH:mm}"
            : latest.RecordTime.ToString("yyyy-MM-dd HH:mm");

        IsDual = metric.Type == MetricType.DualNumeric;
        ShowSecondary = IsDual;
        IsAbnormal = abnormality.IsAbnormal;
        IsPrimaryAbnormal =
            abnormality.IsPrimaryAbnormal || abnormality.BooleanAbnormal || abnormality.CategoryAbnormal;
        IsSecondaryAbnormal = abnormality.IsSecondaryAbnormal;
        ArrowGlyph = abnormality.ArrowGlyph;
        PrimaryArrowGlyph = abnormality.PrimaryArrowGlyph;
        SecondaryArrowGlyph = abnormality.SecondaryArrowGlyph;
        LatestStatusLabel = abnormality.StatusLabel;
    }

    /// <summary>
    /// 更新图表数据点；仅在首次加载或指标定义/主题发生变化时重建 Series/Axes/Sections，
    /// 既避免重复重建导致刷新不同步，又能即时响应编辑指标和深浅色切换。
    /// </summary>
    private void UpdateChartData(HealthMetric metric, IReadOnlyList<MetricRecord> records)
    {
        PrimaryPoints.Clear();
        SecondaryPoints.Clear();

        foreach (var record in records.OrderBy(r => r.RecordTime))
        {
            if (metric.Type is MetricType.Boolean or MetricType.Categorical)
            {
                if (metric.Type == MetricType.Boolean)
                {
                    if (record.IsPositive.HasValue)
                    {
                        PrimaryPoints.Add(new DateTimePoint(record.RecordTime, record.IsPositive.Value ? 1 : 0));
                    }
                }
                else
                {
                    var category = metric.FindCategory(record.CategoryValue);
                    if (category is not null)
                    {
                        PrimaryPoints.Add(new DateTimePoint(record.RecordTime, category.Level));
                    }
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

        var isDark = _themeService.EffectiveTheme == AppTheme.Dark;
        var signature =
            $"{metric.Type}|{metric.ColorHex}|{metric.PrimaryLabel}|{metric.SecondaryLabel}|" +
            $"{metric.MinNormal}|{metric.MaxNormal}|{metric.MinNormal2}|{metric.MaxNormal2}|" +
            $"{metric.CategoryOptions}|{isDark}";

        if (!_chartBuilt || !string.Equals(_chartSignature, signature, StringComparison.Ordinal))
        {
            BuildChart(metric, isDark);
            _chartBuilt = true;
            _chartSignature = signature;
        }
    }

    private void BuildChart(HealthMetric metric, bool isDark)
    {
        var accentSk = new SKColor(
            (byte)(AccentColor.Red * 255),
            (byte)(AccentColor.Green * 255),
            (byte)(AccentColor.Blue * 255));

        var axisLabelColor = isDark ? new SKColor(168, 175, 191) : new SKColor(89, 96, 117);
        var axisSeparatorColor = isDark ? new SKColor(168, 175, 191, 36) : new SKColor(89, 96, 117, 36);
        var dotFillColor = isDark ? new SKColor(0x1C, 0x1F, 0x2A) : SKColors.White;

        var isStepLine = metric.Type is MetricType.Boolean or MetricType.Categorical;

        var series = new List<ISeries>
        {
            CreateLineSeries(
                metric.Type == MetricType.DualNumeric ? metric.PrimaryLabel : metric.Name,
                PrimaryPoints,
                accentSk,
                dotFillColor,
                isStepLine)
        };

        if (metric.Type == MetricType.DualNumeric)
        {
            series.Add(CreateLineSeries(metric.SecondaryLabel, SecondaryPoints, SecondarySeriesSkColor, dotFillColor, false));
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
                LabelsPaint = new SolidColorPaint(axisLabelColor),
                SeparatorsPaint = new SolidColorPaint(axisSeparatorColor) { StrokeThickness = 1 },
                TextSize = 10,
                Padding = new LiveChartsCore.Drawing.Padding(8, 6, 8, 0)
            }
        };

        YAxes = new[] { CreateYAxis(metric, axisLabelColor, axisSeparatorColor) };
        Sections = BuildNormalRangeSections(metric, isDark);
    }

    /// <summary>绘制正常参考区间参考带（浅绿色半透明带 + 虚线边界），直观呈现是否达标。</summary>
    private static RectangularSection[] BuildNormalRangeSections(HealthMetric metric, bool isDark)
    {
        if (metric.Type is not (MetricType.SingleNumeric or MetricType.DualNumeric))
        {
            return Array.Empty<RectangularSection>();
        }

        var list = new List<RectangularSection>();
        var bandAlpha = (byte)(isDark ? 34 : 24);
        var strokeAlpha = (byte)(isDark ? 120 : 100);

        if (metric.MinNormal.HasValue || metric.MaxNormal.HasValue)
        {
            list.Add(new RectangularSection
            {
                Yi = metric.MinNormal,
                Yj = metric.MaxNormal,
                Fill = new SolidColorPaint(new SKColor(0x16, 0xA3, 0x4A, bandAlpha)),
                Stroke = new SolidColorPaint(new SKColor(0x16, 0xA3, 0x4A, strokeAlpha), 1)
                {
                    PathEffect = new DashEffect(new float[] { 4, 4 })
                }
            });
        }

        if (metric.Type == MetricType.DualNumeric && (metric.MinNormal2.HasValue || metric.MaxNormal2.HasValue))
        {
            list.Add(new RectangularSection
            {
                Yi = metric.MinNormal2,
                Yj = metric.MaxNormal2,
                Fill = new SolidColorPaint(new SKColor(0x38, 0xBD, 0xF8, bandAlpha)),
                Stroke = new SolidColorPaint(new SKColor(0x38, 0xBD, 0xF8, strokeAlpha), 1)
                {
                    PathEffect = new DashEffect(new float[] { 4, 4 })
                }
            });
        }

        return list.ToArray();
    }

    private static Axis CreateYAxis(HealthMetric metric, SKColor labelColor, SKColor separatorColor)
    {
        if (metric.Type == MetricType.Boolean)
        {
            return new Axis
            {
                MinLimit = -0.2,
                MaxLimit = 1.2,
                MinStep = 1,
                Labeler = value => value >= 0.5 ? "1" : "0",
                LabelsPaint = new SolidColorPaint(labelColor),
                SeparatorsPaint = new SolidColorPaint(separatorColor) { StrokeThickness = 1 },
                TextSize = 11
            };
        }

        if (metric.Type == MetricType.Categorical)
        {
            var maxLevel = Math.Max(1, metric.Categories.Count - 1);

            return new Axis
            {
                MinLimit = -0.2,
                MaxLimit = maxLevel + 0.2,
                MinStep = 1,
                Labeler = value => value.ToString("0"),
                LabelsPaint = new SolidColorPaint(labelColor),
                SeparatorsPaint = new SolidColorPaint(separatorColor) { StrokeThickness = 1 },
                TextSize = 11
            };
        }

        return new Axis
        {
            Labeler = value => value.ToString("0.##"),
            LabelsPaint = new SolidColorPaint(labelColor),
            SeparatorsPaint = new SolidColorPaint(separatorColor) { StrokeThickness = 1 },
            TextSize = 11
        };
    }

    private static ISeries CreateLineSeries(
        string name,
        ObservableCollection<DateTimePoint> points,
        SKColor color,
        SKColor dotFillColor,
        bool isStepLine)
    {
        if (isStepLine)
        {
            return new StepLineSeries<DateTimePoint>
            {
                Name = name,
                Values = points,
                Stroke = new SolidColorPaint(color, 2.5f),
                Fill = null,
                GeometrySize = 6,
                GeometryStroke = new SolidColorPaint(color, 2),
                GeometryFill = new SolidColorPaint(dotFillColor),
                EnableNullSplitting = true
            };
        }

        return new LineSeries<DateTimePoint>
        {
            Name = name,
            Values = points,
            Stroke = new SolidColorPaint(color, 2.6f),
            Fill = null,
            GeometrySize = 7,
            GeometryStroke = new SolidColorPaint(color, 2),
            GeometryFill = new SolidColorPaint(dotFillColor),
            LineSmoothness = 0.35,
            EnableNullSplitting = true
        };
    }

    private void UpdateTimeline(HealthMetric metric, IReadOnlyList<MetricRecord> records)
    {
        _timelineRecords = records;

        var abnormalCount = records.Count(r => _evaluator.CheckAbnormal(r, metric).IsAbnormal);
        HasAbnormalInRange = abnormalCount > 0;
        if (abnormalCount == 0 && FilterAbnormalHistory)
        {
            FilterAbnormalHistory = false;
        }

        AbnormalFilterText = FilterAbnormalHistory ? "看全部" : $"仅异常 ({abnormalCount})";

        RebuildTimelineGroups(metric);

        HasRecords = records.Count > 0;
        IsEmptyRecords = records.Count == 0;
        RecordCountText = $"共 {records.Count} 条";
    }

    private void RebuildTimelineGroups(HealthMetric metric)
    {
        RecordGroups.Clear();

        var filtered = _timelineRecords
            .OrderByDescending(r => r.RecordTime)
            .Select(r => new RecordItemViewModel(r, metric, _evaluator))
            .Where(item => !FilterAbnormalHistory || item.IsAbnormal)
            .ToList();

        ShowHistoryToggle = filtered.Count > CollapsedRecordLimit;

        var visible = IsHistoryExpanded
            ? filtered
            : filtered.Take(CollapsedRecordLimit).ToList();

        foreach (var group in visible.GroupBy(item => item.Record.RecordTime.Date))
        {
            RecordGroups.Add(new RecordDayGroupViewModel(group.Key, group));
        }

        HistoryToggleText = IsHistoryExpanded
            ? "收起"
            : $"展开全部（{filtered.Count} 条）";

        CanCollapseAtBottom = IsHistoryExpanded && ShowHistoryToggle;
    }

    [RelayCommand]
    private void ToggleHistory()
    {
        if (_metric is null)
        {
            return;
        }

        IsHistoryExpanded = !IsHistoryExpanded;
        RebuildTimelineGroups(_metric);
    }

    [RelayCommand]
    private void ToggleAbnormalHistory()
    {
        if (_metric is null)
        {
            return;
        }

        FilterAbnormalHistory = !FilterAbnormalHistory;
        var abnormalCount = _timelineRecords.Count(r => _evaluator.CheckAbnormal(r, _metric).IsAbnormal);
        AbnormalFilterText = FilterAbnormalHistory ? "看全部" : $"仅异常 ({abnormalCount})";
        RebuildTimelineGroups(_metric);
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
    private async Task EditRecordAsync(RecordItemViewModel? item)
    {
        if (_metric is null || item is null)
        {
            return;
        }

        await _navigator.GoToRecordEntryAsync(_metric.Id, item.Record.Id).ConfigureAwait(true);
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
