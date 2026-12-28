using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>
/// 分类详情页：展示某个分类下的全部指标，可快速记录 / 关注 / 编辑 / 删除或新增归属本分类的指标。
/// </summary>
public partial class GroupMetricsViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    private string? _groupId;
    private string _groupName = string.Empty;

    public GroupMetricsViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator,
        IDialogService dialogService)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;
        _dialogService = dialogService;
    }

    public ObservableCollection<MetricCardViewModel> Metrics { get; } = new();

    [ObservableProperty]
    private string _title = "指标";

    [ObservableProperty]
    private string _subtitle = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEmpty = true;

    public async Task InitializeAsync(string? groupId, string groupName)
    {
        _groupId = groupId;
        _groupName = groupName;
        Title = groupName;
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>页面重新显示时刷新（编辑/新增/删除后返回）。</summary>
    public Task OnAppearingAsync() => LoadAsync();

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var metrics = await _metricService.GetMetricsAsync().ConfigureAwait(true);

            var inGroup = metrics
                .Where(m => string.Equals(m.GroupId, _groupId, StringComparison.Ordinal)
                            || (_groupId is null && string.IsNullOrEmpty(m.GroupId)))
                .ToList();

            var latestRecords = await _metricService
                .GetLatestRecordsAsync(inGroup.Select(m => m.Id))
                .ConfigureAwait(true);

            var counts = await _metricService.GetRecordCountsAsync().ConfigureAwait(true);

            Metrics.Clear();

            foreach (var metric in inGroup)
            {
                latestRecords.TryGetValue(metric.Id, out var latest);
                var abnormality = latest is null
                    ? Models.AbnormalityResult.Normal
                    : _evaluator.CheckAbnormal(latest, metric);

                counts.TryGetValue(metric.Id, out var count);

                Metrics.Add(new MetricCardViewModel(metric, latest, abnormality, _evaluator)
                {
                    RecordCount = count
                });
            }

            IsEmpty = Metrics.Count == 0;
            var followedCount = Metrics.Count(m => m.IsFollowed);
            Subtitle = $"共 {Metrics.Count} 项 · 已关注 {followedCount} 项";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    /// <summary>在该分类下新建指标时自动预选当前分类。</summary>
    [RelayCommand]
    private async Task AddAsync()
    {
        await _navigator.GoToMetricEditorAsync(metricId: null, defaultGroupId: _groupId).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task OpenAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToMetricDetailAsync(card.Metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task RecordAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToRecordEntryAsync(card.Metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task EditAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToMetricEditorAsync(card.Metric.Id).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ToggleFollowAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _metricService.SetFollowedAsync(card.Metric.Id, !card.IsFollowed).ConfigureAwait(true);
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("删除指标", $"确定删除「{card.Name}」及其所有记录吗？此操作不可恢复。", "删除", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        await _metricService.DeleteMetricAsync(card.Metric.Id).ConfigureAwait(true);
        await LoadAsync().ConfigureAwait(true);
    }
}
