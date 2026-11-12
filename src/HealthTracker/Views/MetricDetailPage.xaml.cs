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
}
