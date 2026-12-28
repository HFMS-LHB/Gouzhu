using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Models;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

/// <summary>备份与恢复：本地自动备份、保留条数、自定义文件夹，以及 WebDAV 备份/恢复。</summary>
public partial class BackupViewModel : ObservableObject
{
    private readonly IBackupService _backupService;
    private readonly IBackupSettingsService _settingsService;
    private readonly IDialogService _dialogService;

    private BackupSettings _settings = new();

    private readonly List<BackupFileInfo> _allLocal = new();
    private readonly List<RemoteBackupInfo> _allRemote = new();

    private const int ListPageSize = 5;

    public BackupViewModel(
        IBackupService backupService,
        IBackupSettingsService settingsService,
        IDialogService dialogService)
    {
        _backupService = backupService;
        _settingsService = settingsService;
        _dialogService = dialogService;
    }

    public ObservableCollection<BackupFileInfo> LocalBackups { get; } = new();

    public ObservableCollection<RemoteBackupInfo> RemoteBackups { get; } = new();

    [ObservableProperty]
    private bool _autoBackup = true;

    [ObservableProperty]
    private string _keepCountText = "10";

    [ObservableProperty]
    private string _folder = string.Empty;

    [ObservableProperty]
    private string _webDavUrl = string.Empty;

    [ObservableProperty]
    private string _webDavUser = string.Empty;

    [ObservableProperty]
    private string _webDavPassword = string.Empty;

    [ObservableProperty]
    private string _webDavDirectory = string.Empty;

    [ObservableProperty]
    private string _encryptPassword = string.Empty;

    [ObservableProperty]
    private bool _showWebDavPassword;

    [ObservableProperty]
    private bool _showEncryptPassword;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isStatusError;

    [ObservableProperty]
    private string _lastBackupText = "还没有备份记录";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _hasLocalBackups;

    [ObservableProperty]
    private bool _noLocalBackups = true;

    [ObservableProperty]
    private bool _hasRemoteBackups;

    [ObservableProperty]
    private bool _noRemoteBackups = true;

    [ObservableProperty]
    private bool _isLocalExpanded;

    [ObservableProperty]
    private bool _isRemoteExpanded;

    [ObservableProperty]
    private string _localToggleText = string.Empty;

    [ObservableProperty]
    private string _remoteToggleText = string.Empty;

    [ObservableProperty]
    private bool _showLocalToggle;

    [ObservableProperty]
    private bool _showRemoteToggle;

    public bool IsNotBusy => !IsBusy;

    public bool HasStatusText => !string.IsNullOrWhiteSpace(StatusText);

    public bool HideWebDavPassword => !ShowWebDavPassword;

    public bool HideEncryptPassword => !ShowEncryptPassword;

    public string WebDavPasswordToggleText => ShowWebDavPassword ? "隐藏" : "显示";

    public string EncryptPasswordToggleText => ShowEncryptPassword ? "隐藏" : "显示";

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnStatusTextChanged(string value) => OnPropertyChanged(nameof(HasStatusText));

    partial void OnShowWebDavPasswordChanged(bool value)
    {
        OnPropertyChanged(nameof(HideWebDavPassword));
        OnPropertyChanged(nameof(WebDavPasswordToggleText));
    }

    partial void OnShowEncryptPasswordChanged(bool value)
    {
        OnPropertyChanged(nameof(HideEncryptPassword));
        OnPropertyChanged(nameof(EncryptPasswordToggleText));
    }

    partial void OnHasLocalBackupsChanged(bool value) => NoLocalBackups = !value;

    partial void OnHasRemoteBackupsChanged(bool value) => NoRemoteBackups = !value;

    public string DefaultFolderHint => $"默认：{_settingsService.DefaultFolder}";

    public async Task LoadAsync()
    {
        _settings = await _settingsService.LoadWithSecretsAsync().ConfigureAwait(true);

        AutoBackup = _settings.AutoBackup;
        KeepCountText = _settings.KeepCount.ToString();
        Folder = _settings.Folder;
        WebDavUrl = _settings.WebDavUrl;
        WebDavUser = _settings.WebDavUser;
        WebDavPassword = _settings.WebDavPassword;
        WebDavDirectory = _settings.WebDavDirectory;
        EncryptPassword = _settings.EncryptPassword;

        UpdateLastBackupText();
        await RefreshLocalAsync().ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(_settings.WebDavUrl))
        {
            await RefreshRemoteCoreAsync(showErrors: false).ConfigureAwait(true);
        }
    }

    private void SetSuccess(string message)
    {
        IsStatusError = false;
        StatusText = message;
    }

    private void SetError(string message)
    {
        IsStatusError = true;
        StatusText = message;
    }

    [RelayCommand]
    private void ToggleWebDavPassword() => ShowWebDavPassword = !ShowWebDavPassword;

    [RelayCommand]
    private void ToggleEncryptPassword() => ShowEncryptPassword = !ShowEncryptPassword;

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!TryCollectForBackup(out var settings))
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            SetSuccess("备份设置已保存");
            await RefreshLocalAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetError($"保存设置失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        if (IsBusy || !TryCollectForBackup(out var settings))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var path = await _backupService.CreateLocalBackupAsync(settings).ConfigureAwait(true);
            SetSuccess($"已备份到 {path}");
            UpdateLastBackupText();
            await RefreshLocalAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetError($"备份失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshLocalAsync()
    {
        try
        {
            var files = await _backupService.ListLocalBackupsAsync(_settings).ConfigureAwait(true);

            _allLocal.Clear();
            _allLocal.AddRange(files);
            ApplyLocalPage();
        }
        catch (Exception ex)
        {
            SetError($"读取备份目录失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task RestoreLocalAsync(BackupFileInfo? file)
    {
        if (file is null || IsBusy)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("恢复备份", $"将用「{file.FileName}」覆盖当前全部数据（分类、指标、记录），是否继续？", "恢复", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        await RestoreLocalCoreAsync(file).ConfigureAwait(true);
    }

    private async Task RestoreLocalCoreAsync(BackupFileInfo file)
    {
        IsBusy = true;
        try
        {
            await _backupService.RestoreLocalBackupAsync(_settings, file.FilePath).ConfigureAwait(true);
            SetSuccess($"已从「{file.FileName}」恢复");
        }
        catch (Exception ex)
        {
            SetError($"恢复失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteLocalAsync(BackupFileInfo? file)
    {
        if (file is null || IsBusy)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("删除备份", $"确定删除「{file.FileName}」吗？", "删除", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _backupService.DeleteLocalBackupAsync(file.FilePath).ConfigureAwait(true);
            SetSuccess("已删除备份文件");
            await RefreshLocalAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task TestWebDavAsync()
    {
        if (IsBusy || !TryCollectForWebDav(out var settings))
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            await _backupService.TestWebDavAsync(settings).ConfigureAwait(true);
            SetSuccess("WebDAV 连接成功");
            await RefreshRemoteCoreAsync(showErrors: true).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetError($"连接失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UploadWebDavAsync()
    {
        if (IsBusy || !TryCollectForWebDav(out var settings))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.EncryptPassword))
        {
            SetError("请先设置加密口令（WebDAV 备份会加密上传）");
            return;
        }

        IsBusy = true;
        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            var name = await _backupService.UploadWebDavAsync(settings).ConfigureAwait(true);
            SetSuccess($"已上传 {name}");
            UpdateLastBackupText();
            await RefreshRemoteCoreAsync(showErrors: true).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetError($"上传失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshRemoteAsync()
    {
        if (IsBusy)
        {
            return;
        }

        await RefreshRemoteCoreAsync(showErrors: true).ConfigureAwait(true);
    }

    private async Task RefreshRemoteCoreAsync(bool showErrors)
    {
        if (string.IsNullOrWhiteSpace(WebDavUrl))
        {
            return;
        }

        try
        {
            var settings = BuildSettings(BackupSettingsService.DefaultKeepCount);
            var files = await _backupService.ListWebDavAsync(settings).ConfigureAwait(true);

            _allRemote.Clear();
            _allRemote.AddRange(files);
            ApplyRemotePage();
        }
        catch (Exception ex)
        {
            if (showErrors)
            {
                SetError($"读取云端备份失败：{ex.Message}");
            }
        }
    }

    [RelayCommand]
    private async Task RestoreRemoteAsync(RemoteBackupInfo? file)
    {
        if (file is null || IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EncryptPassword))
        {
            SetError("请先填写加密口令");
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("从云端恢复", $"将用「{file.FileName}」覆盖当前全部数据，是否继续？", "恢复", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var settings = BuildSettings(BackupSettingsService.DefaultKeepCount);
            await _backupService.RestoreFromWebDavAsync(settings, file.FileName).ConfigureAwait(true);
            SetSuccess($"已从云端「{file.FileName}」恢复");
        }
        catch (Exception ex)
        {
            SetError($"恢复失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private BackupSettings BuildSettings(int keepCount)
    {
        return new BackupSettings
        {
            AutoBackup = AutoBackup,
            KeepCount = keepCount,
            Folder = Folder?.Trim() ?? string.Empty,
            WebDavUrl = WebDavUrl?.Trim() ?? string.Empty,
            WebDavUser = WebDavUser?.Trim() ?? string.Empty,
            WebDavDirectory = WebDavDirectory?.Trim() ?? string.Empty,
            WebDavPassword = WebDavPassword ?? string.Empty,
            EncryptPassword = EncryptPassword ?? string.Empty
        };
    }

    private bool TryParseKeepCount(out int keep)
    {
        keep = BackupSettingsService.DefaultKeepCount;

        if (!int.TryParse(KeepCountText?.Trim(), out var parsed))
        {
            SetError("请填写 1~100 之间的保留条数");
            return false;
        }

        if (parsed < BackupSettingsService.MinKeepCount || parsed > BackupSettingsService.MaxKeepCount)
        {
            SetError($"保留条数需在 {BackupSettingsService.MinKeepCount}~{BackupSettingsService.MaxKeepCount} 之间");
            return false;
        }

        keep = parsed;
        return true;
    }

    private bool TryCollectForBackup(out BackupSettings settings)
    {
        if (!TryParseKeepCount(out var keep))
        {
            settings = new BackupSettings();
            return false;
        }

        settings = BuildSettings(keep);
        return true;
    }

    private bool TryCollectForWebDav(out BackupSettings settings)
    {
        if (string.IsNullOrWhiteSpace(WebDavUrl))
        {
            SetError("请填写 WebDAV 服务器地址");
            settings = new BackupSettings();
            return false;
        }

        if (!TryParseKeepCount(out var keep))
        {
            settings = new BackupSettings();
            return false;
        }

        settings = BuildSettings(keep);
        return true;
    }

    [RelayCommand]
    private void ToggleLocal()
    {
        IsLocalExpanded = !IsLocalExpanded;
        ApplyLocalPage();
    }

    [RelayCommand]
    private void ToggleRemote()
    {
        IsRemoteExpanded = !IsRemoteExpanded;
        ApplyRemotePage();
    }

    private void ApplyLocalPage()
    {
        LocalBackups.Clear();

        foreach (var file in Page(_allLocal, IsLocalExpanded))
        {
            LocalBackups.Add(file);
        }

        HasLocalBackups = _allLocal.Count > 0;
        ShowLocalToggle = _allLocal.Count > ListPageSize;
        LocalToggleText = IsLocalExpanded ? "收起" : $"展开全部（{_allLocal.Count} 条）";
    }

    private void ApplyRemotePage()
    {
        RemoteBackups.Clear();

        foreach (var file in Page(_allRemote, IsRemoteExpanded))
        {
            RemoteBackups.Add(file);
        }

        HasRemoteBackups = _allRemote.Count > 0;
        ShowRemoteToggle = _allRemote.Count > ListPageSize;
        RemoteToggleText = IsRemoteExpanded ? "收起" : $"展开全部（{_allRemote.Count} 条）";
    }

    private static IEnumerable<T> Page<T>(IReadOnlyList<T> items, bool expanded)
        => expanded ? items : items.Take(ListPageSize);

    private void UpdateLastBackupText()
    {
        var last = _backupService.LastBackupAt;
        LastBackupText = last is null
            ? "还没有备份记录"
            : $"上次备份：{last:yyyy-MM-dd HH:mm}";
    }
}
