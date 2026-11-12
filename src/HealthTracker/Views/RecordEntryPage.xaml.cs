using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class RecordEntryPage : ContentPage
{
    public RecordEntryPage(RecordEntryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
