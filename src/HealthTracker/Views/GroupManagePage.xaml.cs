using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class GroupManagePage : ContentPage
{
    private readonly GroupManageViewModel _viewModel;

    public GroupManagePage(GroupManageViewModel viewModel)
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
            System.Diagnostics.Debug.WriteLine($"加载分类管理失败: {ex}");
        }
    }
}
