using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>指标管理首页里的一个分类卡片。</summary>
public sealed class MetricGroupCardViewModel
{
    public MetricGroupCardViewModel(string? groupId, string name, IReadOnlyList<MetricCardViewModel> items)
    {
        GroupId = groupId;
        Name = name;
        Count = items.Count;

        var preview = string.Join("、", items.Take(3).Select(i => i.Name));
        Preview = items.Count > 3 ? $"{preview} …" : preview;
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
/// 指标管理首页：先展示分类卡片，点击后进入分类下的指标列表。
/// </summary>
public partial class MetricsViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;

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

            var cards = metrics
                .Select(m => new MetricCardViewModel(m, null, Models.AbnormalityResult.Normal, _evaluator))
                .ToList();

            GroupCards.Clear();

            foreach (var group in groups)
            {
                var items = cards
                    .Where(c => string.Equals(c.Metric.GroupId, group.Id, StringComparison.Ordinal))
                    .ToList();

                if (items.Count > 0)
                {
                    GroupCards.Add(new MetricGroupCardViewModel(group.Id, group.Name, items));
                }
            }

            var ungrouped = cards.Where(c => string.IsNullOrEmpty(c.Metric.GroupId)).ToList();
            if (ungrouped.Count > 0)
            {
                GroupCards.Add(new MetricGroupCardViewModel(null, "未分类", ungrouped));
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
    private async Task ManageGroupsAsync()
    {
        await _navigator.GoToGroupManageAsync().ConfigureAwait(true);
    }

    /// <summary>手指向左滑 → 切到"设置"页。</summary>
    [RelayCommand]
    private Task SwipeLeftAsync() => _navigator.GoToTabAsync(2);

    /// <summary>手指向右滑 → 切到"健康"页。</summary>
    [RelayCommand]
    private Task SwipeRightAsync() => _navigator.GoToTabAsync(0);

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
