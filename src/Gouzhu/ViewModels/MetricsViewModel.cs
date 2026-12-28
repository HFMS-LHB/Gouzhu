using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>指标管理首页里的一个分类卡片。</summary>
public sealed class MetricGroupCardViewModel
{
    public MetricGroupCardViewModel(string? groupId, string name, IReadOnlyList<MetricCardViewModel> items)
    {
        GroupId = groupId;
        Name = name;
        Count = items.Count;

        if (items.Count == 0)
        {
            Preview = "暂无指标，点击进入添加";
        }
        else
        {
            var preview = string.Join("、", items.Take(3).Select(i => i.Name));
            Preview = items.Count > 3 ? $"{preview} …" : preview;
        }
    }

    /// <summary>分类 Id；null 表示"未分类"。</summary>
    public string? GroupId { get; }

    public string Name { get; }

    public int Count { get; }

    public string CountText => $"{Count} 项";

    public string Preview { get; }

    public bool IsUngrouped => string.IsNullOrEmpty(GroupId);
}

/// <summary>
/// 指标管理首页：支持按名称/单位实时搜索全部指标，以及展示所有分类（含新建空分类）并支持拖拽排序。
/// </summary>
public partial class MetricsViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;

    private readonly List<MetricCardViewModel> _allMetrics = new();

    public MetricsViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;
    }

    public ObservableCollection<MetricGroupCardViewModel> GroupCards { get; } = new();

    public ObservableCollection<MetricCardViewModel> SearchResults { get; } = new();

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private bool _hasNoSearchResults;

    public bool ShowGroupGrid => !IsSearching;

    partial void OnIsSearchingChanged(bool value) => OnPropertyChanged(nameof(ShowGroupGrid));

    partial void OnSearchQueryChanged(string value)
    {
        ApplySearchFilter();
    }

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

            _allMetrics.Clear();
            foreach (var metric in metrics)
            {
                latestRecords.TryGetValue(metric.Id, out var latest);
                var abnormality = latest is null
                    ? Models.AbnormalityResult.Normal
                    : _evaluator.CheckAbnormal(latest, metric);
                counts.TryGetValue(metric.Id, out var count);

                _allMetrics.Add(new MetricCardViewModel(metric, latest, abnormality, _evaluator)
                {
                    RecordCount = count
                });
            }

            GroupCards.Clear();

            // 展示所有分类（包含刚刚新建但尚未添加指标的空分类，避免新建后"消失"）
            foreach (var group in groups)
            {
                var items = _allMetrics
                    .Where(c => string.Equals(c.Metric.GroupId, group.Id, StringComparison.Ordinal))
                    .ToList();

                GroupCards.Add(new MetricGroupCardViewModel(group.Id, group.Name, items));
            }

            var ungrouped = _allMetrics.Where(c => string.IsNullOrEmpty(c.Metric.GroupId)).ToList();
            if (ungrouped.Count > 0)
            {
                GroupCards.Add(new MetricGroupCardViewModel(null, "未分类", ungrouped));
            }

            IsEmpty = GroupCards.Count == 0 && _allMetrics.Count == 0;
            ApplySearchFilter();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplySearchFilter()
    {
        var query = SearchQuery?.Trim() ?? string.Empty;
        IsSearching = query.Length > 0;

        SearchResults.Clear();

        if (!IsSearching)
        {
            HasNoSearchResults = false;
            return;
        }

        foreach (var card in _allMetrics)
        {
            if (card.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || card.Unit.Contains(query, StringComparison.OrdinalIgnoreCase)
                || card.TypeName.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                SearchResults.Add(card);
            }
        }

        HasNoSearchResults = SearchResults.Count == 0;
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchQuery = string.Empty;
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private async Task ManageGroupsAsync()
    {
        await _navigator.GoToGroupManageAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        await _navigator.GoToMetricEditorAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task OpenGroupAsync(MetricGroupCardViewModel? group)
    {
        if (group is null)
        {
            return;
        }

        await _navigator.GoToGroupMetricsAsync(group.GroupId, group.Name).ConfigureAwait(true);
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
    private async Task ToggleFollowAsync(MetricCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        await _metricService.SetFollowedAsync(card.Metric.Id, !card.IsFollowed).ConfigureAwait(true);
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>拖拽排序：把分类卡片拖到目标分类的位置，并持久化新顺序（"未分类"不参与）。</summary>
    public async Task MoveGroupCardAsync(string? draggedGroupId, string? targetGroupId)
    {
        if (string.IsNullOrEmpty(draggedGroupId)
            || string.IsNullOrEmpty(targetGroupId)
            || string.Equals(draggedGroupId, targetGroupId, StringComparison.Ordinal))
        {
            return;
        }

        var fromIndex = -1;
        var toIndex = -1;

        for (var i = 0; i < GroupCards.Count; i++)
        {
            if (string.Equals(GroupCards[i].GroupId, draggedGroupId, StringComparison.Ordinal))
            {
                fromIndex = i;
            }

            if (string.Equals(GroupCards[i].GroupId, targetGroupId, StringComparison.Ordinal))
            {
                toIndex = i;
            }
        }

        if (fromIndex < 0 || toIndex < 0)
        {
            return;
        }

        GroupCards.Move(fromIndex, toIndex);

        await _metricService
            .SaveGroupSortOrdersAsync(
                GroupCards
                    .Where(g => !string.IsNullOrEmpty(g.GroupId))
                    .Select(g => g.GroupId!)
                    .ToList())
            .ConfigureAwait(true);
    }
}
