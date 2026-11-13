using HealthTracker.Services;
using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class MetricsPage : ContentPage
{
    private readonly MetricsViewModel _viewModel;
    private string? _draggedGroupId;

    public MetricsPage(MetricsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        // 分类卡片区域保留拖拽排序，只在标题区域支持左右滑动切换
        SwipeTabGestures.Attach(CategoryHeader, _viewModel.SwipeLeftCommand, _viewModel.SwipeRightCommand);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"加载指标列表失败: {ex}");
        }
    }

    private void OnGroupCardDragStarting(object? sender, DragStartingEventArgs e)
    {

        if ((sender as BindableObject)?.BindingContext is not MetricGroupCardViewModel card)
        {
            return;
        }

        _draggedGroupId = card.GroupId;
        e.Data.Properties["groupId"] = card.GroupId ?? string.Empty;
        e.Data.Text = card.Name;
    }

    private async void OnGroupCardDrop(object? sender, DropEventArgs e)
    {

        if ((sender as BindableObject)?.BindingContext is not MetricGroupCardViewModel target)
        {
            return;
        }

        var draggedId = _draggedGroupId;

        if (draggedId is null && e.Data.Properties.TryGetValue("groupId", out var value))
        {
            draggedId = value as string;
        }

        if (string.IsNullOrEmpty(draggedId))
        {
            return;
        }

        _draggedGroupId = null;
        e.Handled = true;

        await _viewModel.MoveGroupCardAsync(draggedId, target.GroupId);
    }

}


