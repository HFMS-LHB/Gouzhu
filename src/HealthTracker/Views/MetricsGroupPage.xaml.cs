using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class MetricsGroupPage : ContentPage
{
    private readonly GroupMetricsViewModel _viewModel;

    public MetricsGroupPage(GroupMetricsViewModel viewModel)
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
            System.Diagnostics.Debug.WriteLine($"加载分类指标失败: {ex}");
        }
    }
}
