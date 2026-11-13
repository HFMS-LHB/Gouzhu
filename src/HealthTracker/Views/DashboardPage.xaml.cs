using HealthTracker.Services;
using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class DashboardPage : ContentPage
{
    private readonly DashboardViewModel _viewModel;
    private string? _draggedMetricId;

    public DashboardPage(DashboardViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        // 只给非滚动/非拖拽区域挂滑动切换，卡片区域保留滚动与拖拽排序
        SwipeTabGestures.Attach(SummaryCard, _viewModel.SwipeLeftCommand, _viewModel.SwipeRightCommand);
        SwipeTabGestures.Attach(MetricsHeader, _viewModel.SwipeLeftCommand, _viewModel.SwipeRightCommand);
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
            System.Diagnostics.Debug.WriteLine($"加载仪表盘失败: {ex}");
        }
    }

    /// <summary>纯视图行为：记录被拖动的卡片，转交给 ViewModel 处理排序。</summary>
    private void OnCardDragStarting(object? sender, DragStartingEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not MetricCardViewModel card)
        {
            return;
        }

        _draggedMetricId = card.Metric.Id;
        e.Data.Properties["metricId"] = card.Metric.Id;
        e.Data.Text = card.Name;
    }

    private async void OnCardDrop(object? sender, DropEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not MetricCardViewModel target)
        {
            return;
        }

        var draggedId = _draggedMetricId;

        if (draggedId is null && e.Data.Properties.TryGetValue("metricId", out var value))
        {
            draggedId = value as string;
        }

        if (string.IsNullOrEmpty(draggedId))
        {
            return;
        }

        _draggedMetricId = null;
        e.Handled = true;

        await _viewModel.MoveCardAsync(draggedId, target.Metric.Id);
    }
}

