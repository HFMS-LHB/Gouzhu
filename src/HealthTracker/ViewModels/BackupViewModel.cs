using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Models;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>备份与恢复：本地自动备份、保留条数、自定义文件夹，以及 WebDAV 备份/恢复。</summary>
public partial class BackupViewModel : ObservableObject
{
    private readonly IBackupService _backupService;
    private readonly IBackupSettingsService _settingsService;
    private readonly IDialogService _dialogService;

    private BackupSettings _settings = new();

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
    private string _keepCountText = "100";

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
    private string _statusText = string.Empty;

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

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var settings = CollectSettings();

        if (!TryValidateKeepCount(settings.KeepCount, out var keep))
        {
            StatusText = "保留条数需要是大于 0 的整数";
            return;
        }

        settings.KeepCount = keep;

        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            StatusText = "备份设置已保存";
            await RefreshLocalAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusText = $"保存设置失败：{ex.Message}";
        }
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        if (!TryCollectForBackup(out var settings))
        {
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var path = await _backupService.CreateLocalBackupAsync(settings).ConfigureAwait(true);
            StatusText = $"已备份到 {path}";
            UpdateLastBackupText();
            await RefreshLocalAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusText = $"备份失败：{ex.Message}";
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
            LocalBackups.Clear();

            foreach (var file in files)
            {
                LocalBackups.Add(file);
            }

            HasLocalBackups = LocalBackups.Count > 0;
        }
        catch (Exception ex)
        {
            StatusText = $"读取备份目录失败：{ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RestoreLocalAsync(BackupFileInfo? file)
    {
        if (file is null)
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
            StatusText = $"已从「{file.FileName}」恢复";
        }
        catch (Exception ex)
        {
            StatusText = $"恢复失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteLocalAsync(BackupFileInfo? file)
    {
        if (file is null)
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

        await _backupService.DeleteLocalBackupAsync(file.FilePath).ConfigureAwait(true);
        StatusText = "已删除备份文件";
        await RefreshLocalAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task TestWebDavAsync()
    {
        if (!TryCollectForWebDav(out var settings))
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            await _backupService.TestWebDavAsync(settings).ConfigureAwait(true);
            StatusText = "WebDAV 连接成功";
            await RefreshRemoteCoreAsync(showErrors: true).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusText = $"连接失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UploadWebDavAsync()
    {
        if (!TryCollectForWebDav(out var settings))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.EncryptPassword))
        {
            StatusText = "请先设置加密口令（WebDAV 备份会加密上传）";
            return;
        }

        IsBusy = true;
        try
        {
            await _settingsService.SaveAsync(settings).ConfigureAwait(true);
            _settings = settings;
            var name = await _backupService.UploadWebDavAsync(settings).ConfigureAwait(true);
            StatusText = $"已上传 {name}";
            UpdateLastBackupText();
            await RefreshRemoteCoreAsync(showErrors: true).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusText = $"上传失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshRemoteAsync()
    {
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
            var settings = CollectSettings();
            var files = await _backupService.ListWebDavAsync(settings).ConfigureAwait(true);

            RemoteBackups.Clear();

            foreach (var file in files)
            {
                RemoteBackups.Add(file);
            }

            HasRemoteBackups = RemoteBackups.Count > 0;
        }
        catch (Exception ex)
        {
            if (showErrors)
            {
                StatusText = $"读取云端备份失败：{ex.Message}";
            }
        }
    }

    [RelayCommand]
    private async Task RestoreRemoteAsync(RemoteBackupInfo? file)
    {
        if (file is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EncryptPassword))
        {
            StatusText = "请先填写加密口令";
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
            var settings = CollectSettings();
            await _backupService.RestoreFromWebDavAsync(settings, file.FileName).ConfigureAwait(true);
            StatusText = $"已从云端「{file.FileName}」恢复";
        }
        catch (Exception ex)
        {
            StatusText = $"恢复失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private BackupSettings CollectSettings()
    {
        return new BackupSettings
        {
            AutoBackup = AutoBackup,
            KeepCount = int.TryParse(KeepCountText, out var keep) ? keep : 100,
            Folder = Folder?.Trim() ?? string.Empty,
            WebDavUrl = WebDavUrl?.Trim() ?? string.Empty,
            WebDavUser = WebDavUser?.Trim() ?? string.Empty,
            WebDavDirectory = WebDavDirectory?.Trim() ?? string.Empty,
            WebDavPassword = WebDavPassword ?? string.Empty,
            EncryptPassword = EncryptPassword ?? string.Empty
        };
    }

    private bool TryCollectForBackup(out BackupSettings settings)
    {
        settings = CollectSettings();

        if (!TryValidateKeepCount(settings.KeepCount, out var keep))
        {
            StatusText = "保留条数需要是大于 0 的整数";
            return false;
        }

        settings.KeepCount = keep;
        return true;
    }

    private bool TryCollectForWebDav(out BackupSettings settings)
    {
        settings = CollectSettings();

        if (string.IsNullOrWhiteSpace(settings.WebDavUrl))
        {
            StatusText = "请填写 WebDAV 服务器地址";
            return false;
        }

        if (!TryValidateKeepCount(settings.KeepCount, out var keep))
        {
            StatusText = "保留条数需要是大于 0 的整数";
            return false;
        }

        settings.KeepCount = keep;
        return true;
    }

    private static bool TryValidateKeepCount(int value, out int keep)
    {
        keep = value;

        if (value <= 0)
        {
            return false;
        }

        return true;
    }

    private void UpdateLastBackupText()
    {
        var last = _backupService.LastBackupAt;
        LastBackupText = last is null
            ? "还没有备份记录"
            : $"上次备份：{last:yyyy-MM-dd HH:mm}";
    }
}
