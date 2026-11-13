using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>
/// 设置页：明暗主题（浅色 / 深色 / 跟随系统）与数据管理。
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly IHealthMetricService _metricService;
    private readonly IDialogService _dialogService;
    private readonly INavigator _navigator;

    public SettingsViewModel(
        IThemeService themeService,
        IHealthMetricService metricService,
        IDialogService dialogService,
        INavigator navigator)
    {
        _themeService = themeService;
        _metricService = metricService;
        _dialogService = dialogService;
        _navigator = navigator;

        AppVersionText = $"版本 {AppInfo.Current.VersionString}（{AppInfo.Current.BuildString}）";
        SyncThemeFlags();
    }

    [ObservableProperty]
    private bool _isSystemTheme;

    [ObservableProperty]
    private bool _isLightTheme;

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private string _appVersionText;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public void SyncThemeFlags()
    {
        IsSystemTheme = _themeService.Current == ThemeMode.System;
        IsLightTheme = _themeService.Current == ThemeMode.Light;
        IsDarkTheme = _themeService.Current == ThemeMode.Dark;
    }

    [RelayCommand]
    private void UseSystemTheme()
    {
        _themeService.Apply(ThemeMode.System);
        SyncThemeFlags();
    }

    [RelayCommand]
    private void UseLightTheme()
    {
        _themeService.Apply(ThemeMode.Light);
        SyncThemeFlags();
    }

    [RelayCommand]
    private void UseDarkTheme()
    {
        _themeService.Apply(ThemeMode.Dark);
        SyncThemeFlags();
    }

    /// <summary>已在最后一个标签页，向左滑不处理。</summary>
    [RelayCommand]
    private Task SwipeLeftAsync() => Task.CompletedTask;

    /// <summary>手指向右滑 → 切到"指标"页。</summary>
    [RelayCommand]
    private Task SwipeRightAsync() => _navigator.GoToTabAsync(1);

    [RelayCommand]
    private async Task OpenBackupAsync()
    {
        await _navigator.GoToBackupAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ResetDemoDataAsync()
    {
        var confirmed = await _dialogService
            .ConfirmAsync("载入示例数据", "将清空现有全部指标与记录，并写入示例数据。是否继续？", "继续", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _metricService.ResetDemoDataAsync().ConfigureAwait(true);
            StatusMessage = "已载入示例数据";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LoadDefaultMetricsAsync()
    {
        var confirmed = await _dialogService
            .ConfirmAsync(
                "载入默认指标",
                "将添加一组常见的肾脏病随访指标（不含历史数据），已存在的同名指标会自动跳过。是否继续？",
                "继续",
                "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var added = await _metricService.AddDefaultMetricsAsync().ConfigureAwait(true);

            StatusMessage = added > 0
                ? $"已添加 {added} 项默认指标"
                : "默认指标已存在，无需重复添加";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearAllDataAsync()
    {
        var confirmed = await _dialogService
            .ConfirmAsync("清空数据", "将删除全部指标与记录，且不可恢复。是否继续？", "清空", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _metricService.ClearAllDataAsync().ConfigureAwait(true);
            StatusMessage = "数据已清空";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
