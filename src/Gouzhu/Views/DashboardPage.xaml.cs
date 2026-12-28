using Gouzhu.ViewModels;

namespace Gouzhu.Views;

public partial class DashboardPage : ContentPage
{
    private readonly DashboardViewModel _viewModel;
    private string? _draggedMetricId;

    public DashboardPage(DashboardViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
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

    /// <summary>纯视图布局：根据页面宽度自适应卡片列数。</summary>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0)
        {
            return;
        }

        var targetSpan = width switch
        {
            < 350 => 1,
            < 860 => 2,
            < 1180 => 3,
            _ => 4
        };

        if (CardsGridLayout.Span != targetSpan)
        {
            CardsGridLayout.Span = targetSpan;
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
