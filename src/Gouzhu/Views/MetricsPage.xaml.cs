using Gouzhu.ViewModels;

namespace Gouzhu.Views;

public partial class MetricsPage : ContentPage
{
    private readonly MetricsViewModel _viewModel;
    private string? _draggedGroupId;

    public MetricsPage(MetricsViewModel viewModel)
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
            System.Diagnostics.Debug.WriteLine($"加载指标列表失败: {ex}");
        }
    }

    /// <summary>纯视图布局：根据页面宽度自适应分类卡片列数。</summary>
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

        if (GroupsGridLayout.Span != targetSpan)
        {
            GroupsGridLayout.Span = targetSpan;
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
