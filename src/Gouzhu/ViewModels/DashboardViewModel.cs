using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>
/// 综合仪表盘：以自适应卡片网格展示关注指标的最新数据、异常筛选与一键快速记录。
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;

    private readonly List<MetricCardViewModel> _allCards = new();

    public DashboardViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;

        RefreshTodayText();
    }

    public ObservableCollection<MetricCardViewModel> Cards { get; } = new();

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private string _todayText = string.Empty;

    [ObservableProperty]
    private string _attentionText = "全部指标正常";

    [ObservableProperty]
    private bool _hasAttention;

    [ObservableProperty]
    private int _abnormalCount;

    [ObservableProperty]
    private string _summaryText = "还没有关注的指标，去指标管理添加关注吧";

    [ObservableProperty]
    private bool _showAbnormalOnly;

    [ObservableProperty]
    private string _filterPillText = "仅看异常";

    [ObservableProperty]
    private string _reorderHintText = "按住卡片拖动可排序 · 点击右上角 + 快速记录";

    partial void OnShowAbnormalOnlyChanged(bool value)
    {
        FilterPillText = value ? "显示全部" : $"仅看异常 ({AbnormalCount})";
        ReorderHintText = value
            ? "当前仅显示异常指标，点击「显示全部」恢复完整列表"
            : "按住卡片拖动可排序 · 点击右上角 + 快速记录";
    }

    /// <summary>页面每次显示时刷新数据。</summary>
    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            RefreshTodayText();

            // 健康管理页只展示用户"关注"的指标
            var metrics = await _metricService.GetMetricsAsync(onlyFollowed: true).ConfigureAwait(true);
            var latestRecords = await _metricService.GetLatestRecordsAsync(metrics.Select(m => m.Id)).ConfigureAwait(true);

            _allCards.Clear();
            var abnormal = 0;

            foreach (var metric in metrics)
            {
                latestRecords.TryGetValue(metric.Id, out var latest);
                var abnormality = latest is null
                    ? Models.AbnormalityResult.Normal
                    : _evaluator.CheckAbnormal(latest, metric);

                if (abnormality.IsAbnormal)
                {
                    abnormal++;
                }

                _allCards.Add(new MetricCardViewModel(metric, latest, abnormality, _evaluator));
            }

            AbnormalCount = abnormal;
            HasAttention = abnormal > 0;
            AttentionText = abnormal > 0 ? $"{abnormal} 项指标需关注" : "全部指标正常";
            SummaryText = metrics.Count > 0 ? $"共 {metrics.Count} 项关注指标" : "暂无关注指标";

            if (abnormal == 0 && ShowAbnormalOnly)
            {
                ShowAbnormalOnly = false;
            }

            FilterPillText = ShowAbnormalOnly ? "显示全部" : $"仅看异常 ({abnormal})";
            ApplyFilter();
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    private void RefreshTodayText()
    {
        TodayText = DateTime.Now.ToString("yyyy年M月d日 dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
    }

    private void ApplyFilter()
    {
        Cards.Clear();

        var source = ShowAbnormalOnly
            ? _allCards.Where(c => c.IsAbnormal)
            : _allCards;

        foreach (var card in source)
        {
            Cards.Add(card);
        }

        IsEmpty = _allCards.Count == 0;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void ToggleAbnormalFilter()
    {
        if (!HasAttention && !ShowAbnormalOnly)
        {
            return;
        }

        ShowAbnormalOnly = !ShowAbnormalOnly;
        ApplyFilter();
    }

    /// <summary>
    /// 拖拽排序：把 <paramref name="draggedMetricId"/> 移动到目标卡片的位置，并持久化新的顺序。
    /// 仅在完整列表下允许排序，避免异常筛选态下改变未显示项的相对顺序。
    /// </summary>
    public async Task MoveCardAsync(string draggedMetricId, string targetMetricId)
    {
        if (ShowAbnormalOnly || string.Equals(draggedMetricId, targetMetricId, StringComparison.Ordinal))
        {
            return;
        }

        var fromIndex = -1;
        var toIndex = -1;

        for (var i = 0; i < Cards.Count; i++)
        {
            if (Cards[i].Metric.Id == draggedMetricId)
            {
                fromIndex = i;
            }

            if (Cards[i].Metric.Id == targetMetricId)
            {
                toIndex = i;
            }
        }

        if (fromIndex < 0 || toIndex < 0)
        {
            return;
        }

        Cards.Move(fromIndex, toIndex);

        var dragged = _allCards[fromIndex];
        _allCards.RemoveAt(fromIndex);
        _allCards.Insert(toIndex, dragged);

        await _metricService
            .SaveSortOrdersAsync(Cards.Select(c => c.Metric.Id).ToList())
            .ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task OpenMetricAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToMetricDetailAsync(card.Metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task QuickRecordAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToRecordEntryAsync(card.Metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task AddMetricAsync()
    {
        await _navigator.GoToMetricEditorAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task OpenMetricsAsync()
    {
        await _navigator.GoToMetricsAsync().ConfigureAwait(true);
    }
}
