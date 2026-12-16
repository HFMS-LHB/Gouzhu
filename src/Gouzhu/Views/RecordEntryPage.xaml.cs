using Gouzhu.ViewModels;

namespace Gouzhu.Views;

public partial class RecordEntryPage : ContentPage
{
    public RecordEntryPage(RecordEntryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
