using HealthTracker.Services;
using HealthTracker.ViewModels;

namespace HealthTracker.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        // 设置页只在滚动容器上挂滑动切换（页面内容可滚动，没有拖拽排序）
        SwipeTabGestures.Attach(SettingsScroll, _viewModel.SwipeLeftCommand, _viewModel.SwipeRightCommand);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.SyncThemeFlags();
    }
}

