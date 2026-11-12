using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class MetricsPage : ContentPage
{
    private readonly MetricsViewModel _viewModel;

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
}
