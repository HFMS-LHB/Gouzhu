using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>
/// 设置页：明暗主题（浅色 / 深色 / 跟随系统）、应用内自动更新检测与数据管理。
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly IHealthMetricService _metricService;
    private readonly IDialogService _dialogService;
    private readonly INavigator _navigator;
    private readonly AppUpdateCoordinator _updateCoordinator;

    private bool _isSyncingCoordinator;

    public SettingsViewModel(
        IThemeService themeService,
        IHealthMetricService metricService,
        IDialogService dialogService,
        INavigator navigator,
        AppUpdateCoordinator updateCoordinator)
    {
        _themeService = themeService;
        _metricService = metricService;
        _dialogService = dialogService;
        _navigator = navigator;
        _updateCoordinator = updateCoordinator;

        AppVersionText = $"v{AppInfo.Current.VersionString}（Build {AppInfo.Current.BuildString}）";
        SyncThemeFlags();

        _updateCoordinator.PropertyChanged += OnUpdateCoordinatorPropertyChanged;
        SyncFromCoordinator();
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

    [ObservableProperty]
    private bool _hasStatusMessage;

    // ===== 自动更新设置与展示状态 =====

    [ObservableProperty]
    private bool _autoCheckOnStartup = true;

    [ObservableProperty]
    private string _updateProxyPrefix = string.Empty;

    [ObservableProperty]
    private string _proxySavedHint = string.Empty;

    [ObservableProperty]
    private bool _hasProxySavedHint;

    [ObservableProperty]
    private bool _isReleaseNotesExpanded;

    public bool IsNotBusy => !IsBusy;

    public bool IsCheckingUpdate => _updateCoordinator.IsChecking;

    public bool IsDownloadingUpdate => _updateCoordinator.IsDownloading;

    public bool CanCheckForUpdate => !_updateCoordinator.IsChecking && !_updateCoordinator.IsDownloading;

    public string CheckUpdateButtonText => _updateCoordinator.IsChecking ? "检查中…" : "检查更新";

    public double UpdateDownloadProgress => _updateCoordinator.DownloadProgress;

    public string UpdateDownloadProgressText => _updateCoordinator.DownloadProgressText;

    public string UpdateStatusText => _updateCoordinator.StatusText;

    public bool HasUpdateStatus => !string.IsNullOrWhiteSpace(_updateCoordinator.StatusText);

    public bool IsUpdateStatusError => _updateCoordinator.StatusTone == UpdateStatusTone.Error;

    public bool IsUpdateStatusSuccess => _updateCoordinator.StatusTone == UpdateStatusTone.Success;

    public bool IsUpdateStatusInfo => _updateCoordinator.StatusTone == UpdateStatusTone.Info;

    public bool IsUpdateStatusNeutral => _updateCoordinator.StatusTone == UpdateStatusTone.Neutral;

    public bool ShowOpenReleasePage =>
        _updateCoordinator.ShowOpenReleaseFallback || _updateCoordinator.AvailableRelease is not null;

    public bool HasAvailableUpdate => _updateCoordinator.AvailableRelease is not null && !_updateCoordinator.IsDownloading;

    public string AvailableVersionTitle => _updateCoordinator.AvailableRelease is { } rel
        ? $"发现新版本 v{rel.VersionText}" + (rel.Asset.Size > 0 ? $" · {rel.Asset.Size / (1024.0 * 1024.0):F1} MB" : string.Empty)
        : string.Empty;

    public string PrimaryInstallButtonText => !string.IsNullOrWhiteSpace(_updateCoordinator.CachedInstallerPath)
        ? "立即安装"
        : "下载并安装";

    public bool CanIgnoreAvailableUpdate =>
        _updateCoordinator.AvailableRelease is { } rel
        && !string.Equals(_updateCoordinator.IgnoredVersion, rel.VersionText, StringComparison.OrdinalIgnoreCase);

    public bool HasReleaseNotes => !string.IsNullOrWhiteSpace(ReleaseNotesText);

    public string ReleaseNotesText => PlatformAppUpdateInstaller.FormatReleaseNotes(_updateCoordinator.AvailableRelease?.Notes);

    public string ReleaseNotesToggleText => IsReleaseNotesExpanded ? "收起说明" : "查看说明";

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnStatusMessageChanged(string value) => HasStatusMessage = !string.IsNullOrWhiteSpace(value);

    partial void OnProxySavedHintChanged(string value) => HasProxySavedHint = !string.IsNullOrWhiteSpace(value);

    partial void OnIsReleaseNotesExpandedChanged(bool value) => OnPropertyChanged(nameof(ReleaseNotesToggleText));

    partial void OnAutoCheckOnStartupChanged(bool value)
    {
        if (_isSyncingCoordinator)
        {
            return;
        }

        _ = PersistAutoCheckAsync(value);
    }

    partial void OnUpdateProxyPrefixChanged(string value)
    {
        if (!string.IsNullOrEmpty(ProxySavedHint))
        {
            ProxySavedHint = string.Empty;
        }
    }

    public async Task OnAppearingAsync()
    {
        SyncThemeFlags();
        await _updateCoordinator.EnsureSettingsLoadedAsync().ConfigureAwait(true);
        SyncFromCoordinator();
    }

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

    [RelayCommand]
    private async Task CheckForUpdateAsync()
    {
        ProxySavedHint = string.Empty;
        _updateCoordinator.AutoCheckOnStartup = AutoCheckOnStartup;
        _updateCoordinator.ProxyPrefix = UpdateProxyPrefix;
        await _updateCoordinator.CheckManuallyAsync().ConfigureAwait(true);
        SyncFromCoordinator();
    }

    [RelayCommand]
    private async Task DownloadAndInstallUpdateAsync()
    {
        ProxySavedHint = string.Empty;
        _updateCoordinator.AutoCheckOnStartup = AutoCheckOnStartup;
        _updateCoordinator.ProxyPrefix = UpdateProxyPrefix;
        await _updateCoordinator.DownloadAndInstallAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void CancelUpdateDownload()
    {
        _updateCoordinator.CancelDownload();
    }

    [RelayCommand]
    private Task IgnoreAvailableUpdateAsync()
        => _updateCoordinator.IgnoreAvailableVersionAsync();

    [RelayCommand]
    private Task OpenReleasePageAsync()
        => _updateCoordinator.OpenReleasePageAsync();

    [RelayCommand]
    private async Task SaveProxyPrefixAsync()
    {
        var saved = await _updateCoordinator.SavePreferencesAsync(AutoCheckOnStartup, UpdateProxyPrefix).ConfigureAwait(true);
        if (saved)
        {
            SyncFromCoordinator();
            ProxySavedHint = "已保存";
        }
        else
        {
            ProxySavedHint = string.Empty;
        }
    }

    [RelayCommand]
    private void ToggleReleaseNotes()
    {
        IsReleaseNotesExpanded = !IsReleaseNotesExpanded;
    }

    [RelayCommand]
    private async Task OpenBackupAsync()
    {
        await _navigator.GoToBackupAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ResetDemoDataAsync()
    {
        if (IsBusy)
        {
            return;
        }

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
        if (IsBusy)
        {
            return;
        }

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
        if (IsBusy)
        {
            return;
        }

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

    private async Task PersistAutoCheckAsync(bool enabled)
    {
        await _updateCoordinator.SavePreferencesAsync(enabled, _updateCoordinator.ProxyPrefix).ConfigureAwait(true);
    }

    private void SyncFromCoordinator()
    {
        _isSyncingCoordinator = true;
        try
        {
            AutoCheckOnStartup = _updateCoordinator.AutoCheckOnStartup;
            UpdateProxyPrefix = _updateCoordinator.ProxyPrefix;
        }
        finally
        {
            _isSyncingCoordinator = false;
        }

        NotifyAllUpdateProperties();
    }

    private void OnUpdateCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppUpdateCoordinator.AutoCheckOnStartup) or nameof(AppUpdateCoordinator.ProxyPrefix))
        {
            _isSyncingCoordinator = true;
            try
            {
                AutoCheckOnStartup = _updateCoordinator.AutoCheckOnStartup;
                UpdateProxyPrefix = _updateCoordinator.ProxyPrefix;
            }
            finally
            {
                _isSyncingCoordinator = false;
            }
        }

        NotifyAllUpdateProperties();
    }

    private void NotifyAllUpdateProperties()
    {
        OnPropertyChanged(nameof(IsCheckingUpdate));
        OnPropertyChanged(nameof(IsDownloadingUpdate));
        OnPropertyChanged(nameof(CanCheckForUpdate));
        OnPropertyChanged(nameof(CheckUpdateButtonText));
        OnPropertyChanged(nameof(UpdateDownloadProgress));
        OnPropertyChanged(nameof(UpdateDownloadProgressText));
        OnPropertyChanged(nameof(UpdateStatusText));
        OnPropertyChanged(nameof(HasUpdateStatus));
        OnPropertyChanged(nameof(IsUpdateStatusError));
        OnPropertyChanged(nameof(IsUpdateStatusSuccess));
        OnPropertyChanged(nameof(IsUpdateStatusInfo));
        OnPropertyChanged(nameof(IsUpdateStatusNeutral));
        OnPropertyChanged(nameof(ShowOpenReleasePage));
        OnPropertyChanged(nameof(HasAvailableUpdate));
        OnPropertyChanged(nameof(AvailableVersionTitle));
        OnPropertyChanged(nameof(PrimaryInstallButtonText));
        OnPropertyChanged(nameof(CanIgnoreAvailableUpdate));
        OnPropertyChanged(nameof(HasReleaseNotes));
        OnPropertyChanged(nameof(ReleaseNotesText));
    }
}
