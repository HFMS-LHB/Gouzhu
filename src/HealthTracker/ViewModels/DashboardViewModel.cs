using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>
/// 综合仪表盘：以卡片网格展示所有指标的最新数据与异常预警。
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;

    public DashboardViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;

        TodayText = DateTime.Now.ToString("yyyy年M月d日 dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
    }

    public ObservableCollection<MetricCardViewModel> Cards { get; } = new();

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private string _todayText;

    [ObservableProperty]
    private string _attentionText = "全部指标正常";

    [ObservableProperty]
    private bool _hasAttention;

    [ObservableProperty]
    private int _abnormalCount;

    [ObservableProperty]
    private string _summaryText = "还没有关注的指标，去指标管理添加关注吧";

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
            // 健康管理页只展示用户"关注"的指标
            var metrics = await _metricService.GetMetricsAsync(onlyFollowed: true).ConfigureAwait(true);
            var latestRecords = await _metricService.GetLatestRecordsAsync(metrics.Select(m => m.Id)).ConfigureAwait(true);

            Cards.Clear();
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

                Cards.Add(new MetricCardViewModel(metric, latest, abnormality, _evaluator));
            }

            IsEmpty = Cards.Count == 0;
            AbnormalCount = abnormal;
            HasAttention = abnormal > 0;
            AttentionText = abnormal > 0 ? $"{abnormal} 项指标需关注" : "全部指标正常";
            SummaryText = $"共 {metrics.Count} 项关注指标";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    /// <summary>手指向左滑 → 切到"指标"页。</summary>
    [RelayCommand]
    private Task SwipeLeftAsync() => _navigator.GoToTabAsync(1);

    /// <summary>已在第一个标签页，向右滑不处理。</summary>
    [RelayCommand]
    private Task SwipeRightAsync() => Task.CompletedTask;

    /// <summary>
    /// 拖拽排序：把 <paramref name="draggedMetricId"/> 移动到目标卡片的位置，并持久化新的顺序。
    /// </summary>
    public async Task MoveCardAsync(string draggedMetricId, string targetMetricId)
    {
        if (string.Equals(draggedMetricId, targetMetricId, StringComparison.Ordinal))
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
