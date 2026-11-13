using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>指标管理页里的一个分类分组（含组内指标）。</summary>
public sealed class MetricGroupSectionViewModel
{
    public MetricGroupSectionViewModel(string name, IEnumerable<MetricCardViewModel> items)
    {
        Name = name;
        Items = new ObservableCollection<MetricCardViewModel>(items);
    }

    public string Name { get; }

    public ObservableCollection<MetricCardViewModel> Items { get; }

    public string CountText => $"{Items.Count} 项";
}

/// <summary>
/// 指标管理：按分类分组列出全部指标，支持新建、编辑、删除。
/// </summary>
public partial class MetricsViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    public MetricsViewModel(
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

    public ObservableCollection<MetricGroupSectionViewModel> Sections { get; } = new();

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEmpty = true;

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var groups = await _metricService.GetGroupsAsync().ConfigureAwait(true);
            var metrics = await _metricService.GetMetricsAsync().ConfigureAwait(true);
            var latestRecords = await _metricService.GetLatestRecordsAsync(metrics.Select(m => m.Id)).ConfigureAwait(true);
            var counts = await _metricService.GetRecordCountsAsync().ConfigureAwait(true);

            var cards = new List<MetricCardViewModel>();

            foreach (var metric in metrics)
            {
                latestRecords.TryGetValue(metric.Id, out var latest);
                var abnormality = latest is null
                    ? Models.AbnormalityResult.Normal
                    : _evaluator.CheckAbnormal(latest, metric);

                counts.TryGetValue(metric.Id, out var count);

                cards.Add(new MetricCardViewModel(metric, latest, abnormality, _evaluator)
                {
                    RecordCount = count
                });
            }

            Sections.Clear();

            foreach (var group in groups)
            {
                var items = cards
                    .Where(c => string.Equals(c.Metric.GroupId, group.Id, StringComparison.Ordinal))
                    .ToList();

                if (items.Count > 0)
                {
                    Sections.Add(new MetricGroupSectionViewModel(group.Name, items));
                }
            }

            var ungrouped = cards.Where(c => string.IsNullOrEmpty(c.Metric.GroupId)).ToList();
            if (ungrouped.Count > 0)
            {
                Sections.Add(new MetricGroupSectionViewModel("未分类", ungrouped));
            }

            IsEmpty = cards.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private async Task AddAsync()
    {
        await _navigator.GoToMetricEditorAsync().ConfigureAwait(true);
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
    private async Task OpenAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _navigator.GoToMetricDetailAsync(card.Metric.Id).ConfigureAwait(true);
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
