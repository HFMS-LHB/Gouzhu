using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>分类管理页里的一行分类。</summary>
public sealed class GroupRowViewModel
{
    public GroupRowViewModel(string id, string name, int metricCount, bool isBuiltIn)
    {
        Id = id;
        Name = name;
        MetricCount = metricCount;
        IsBuiltIn = isBuiltIn;
    }

    public string Id { get; }

    public string Name { get; }

    public int MetricCount { get; }

    public bool IsBuiltIn { get; }

    public string CountText => IsBuiltIn ? $"内置分类 · {MetricCount} 项指标" : $"自定义分类 · {MetricCount} 项指标";
}

/// <summary>
/// 分类管理：改名、删除（二次确认）、拖动排序、新建分类。
/// </summary>
public partial class GroupManageViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IDialogService _dialogService;

    public GroupManageViewModel(IHealthMetricService metricService, IDialogService dialogService)
    {
        _metricService = metricService;
        _dialogService = dialogService;
    }

    public ObservableCollection<GroupRowViewModel> Groups { get; } = new();

    [ObservableProperty]
    private string _newGroupName = string.Empty;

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

            var counts = metrics
                .Where(m => !string.IsNullOrEmpty(m.GroupId))
                .GroupBy(m => m.GroupId!)
                .ToDictionary(g => g.Key, g => g.Count());

            Groups.Clear();

            foreach (var group in groups)
            {
                counts.TryGetValue(group.Id, out var count);
                Groups.Add(new GroupRowViewModel(group.Id, group.Name, count, group.IsBuiltIn));
            }

            IsEmpty = Groups.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var name = NewGroupName.Trim();

        if (name.Length == 0)
        {
            await _dialogService.AlertAsync("新建分类", "请输入分类名称。").ConfigureAwait(true);
            return;
        }

        if (Groups.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            await _dialogService.AlertAsync("新建分类", $"分类「{name}」已存在。").ConfigureAwait(true);
            return;
        }

        await _metricService.AddGroupAsync(name).ConfigureAwait(true);
        NewGroupName = string.Empty;
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task RenameAsync(GroupRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var input = await _dialogService
            .PromptAsync("重命名分类", "输入新的分类名称", row.Name)
            .ConfigureAwait(true);

        if (input is null)
        {
            return;
        }

        var name = input.Trim();

        if (name.Length == 0 || string.Equals(name, row.Name, StringComparison.Ordinal))
        {
            return;
        }

        var renamed = await _metricService.RenameGroupAsync(row.Id, name).ConfigureAwait(true);

        if (!renamed)
        {
            await _dialogService.AlertAsync("重命名分类", $"分类「{name}」已存在。").ConfigureAwait(true);
            return;
        }

        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteAsync(GroupRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var target = row.MetricCount > 0
            ? $"删除分类「{row.Name}」后，该分类下的 {row.MetricCount} 项指标会移到「未分类」，历史记录不受影响。"
            : $"删除分类「{row.Name}」后不可恢复。";

        var first = await _dialogService
            .ConfirmAsync("删除分类", target, "删除", "取消")
            .ConfigureAwait(true);

        if (!first)
        {
            return;
        }

        var second = await _dialogService
            .ConfirmAsync(
                "再次确认删除",
                $"请确认真的要删除分类「{row.Name}」吗？删除后无法恢复。",
                "确认删除",
                "取消")
            .ConfigureAwait(true);

        if (!second)
        {
            return;
        }

        await _metricService.DeleteGroupAsync(row.Id).ConfigureAwait(true);
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>上移一位。</summary>
    [RelayCommand]
    private Task MoveUpAsync(GroupRowViewModel? row) => MoveByAsync(row, -1);

    /// <summary>下移一位。</summary>
    [RelayCommand]
    private Task MoveDownAsync(GroupRowViewModel? row) => MoveByAsync(row, 1);

    private async Task MoveByAsync(GroupRowViewModel? row, int offset)
    {
        if (row is null)
        {
            return;
        }

        var fromIndex = Groups.IndexOf(row);
        var toIndex = fromIndex + offset;

        if (fromIndex < 0 || toIndex < 0 || toIndex >= Groups.Count)
        {
            return;
        }

        Groups.Move(fromIndex, toIndex);

        await _metricService
            .SaveGroupSortOrdersAsync(Groups.Select(g => g.Id).ToList())
            .ConfigureAwait(true);
    }
}

