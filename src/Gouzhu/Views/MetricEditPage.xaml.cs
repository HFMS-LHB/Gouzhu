using Gouzhu.ViewModels;

namespace Gouzhu.Views;

public partial class MetricEditPage : ContentPage
{
    public MetricEditPage(MetricEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
