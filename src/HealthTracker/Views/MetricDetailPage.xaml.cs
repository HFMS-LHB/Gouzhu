using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class MetricDetailPage : ContentPage
{
    private readonly MetricDetailViewModel _viewModel;

    public MetricDetailPage(MetricDetailViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            await _viewModel.OnAppearingAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"加载指标详情失败: {ex}");
        }
    }

    /// <summary>纯视图行为：滚动到一定距离后显示"回到顶部"按钮。</summary>
    private void OnDetailScrolled(object? sender, ScrolledEventArgs e)
    {
        BackToTopButton.IsVisible = e.ScrollY > 360;
    }

    private async void OnBackToTopClicked(object? sender, EventArgs e)
    {
        await DetailScroll.ScrollToAsync(0, 0, true);
    }
}
