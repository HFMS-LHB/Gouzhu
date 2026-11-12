using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class MetricEditPage : ContentPage
{
    public MetricEditPage(MetricEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
