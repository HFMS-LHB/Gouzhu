namespace HealthTracker.Services;

/// <summary>备份相关设置（非敏感项存 Preferences，口令存 SecureStorage）。</summary>
public sealed class BackupSettings
{
    public bool AutoBackup { get; set; } = true;

    public int KeepCount { get; set; } = 10;

    public string Folder { get; set; } = string.Empty;

    public string WebDavUrl { get; set; } = string.Empty;

    public string WebDavUser { get; set; } = string.Empty;

    public string WebDavDirectory { get; set; } = string.Empty;

    public string WebDavPassword { get; set; } = string.Empty;

    public string EncryptPassword { get; set; } = string.Empty;
}

public interface IBackupSettingsService
{
    BackupSettings Load();

    Task<BackupSettings> LoadWithSecretsAsync();

    Task SaveAsync(BackupSettings settings);

    string DefaultFolder { get; }
}

public sealed class BackupSettingsService : IBackupSettingsService
{
    private const string KeyAuto = "backup.auto";
    private const string KeyKeep = "backup.keep";
    private const string KeyFolder = "backup.folder";
    private const string KeyDavUrl = "backup.webdav.url";
    private const string KeyDavUser = "backup.webdav.user";
    private const string KeyDavDir = "backup.webdav.dir";
    private const string KeyDavPassword = "backup.webdav.password";
    private const string KeyEncryptPassword = "backup.encrypt.password";

    public string DefaultFolder => DeviceInfo.Platform == DevicePlatform.WinUI
        ? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "苟住备份")
        : Path.Combine(FileSystem.AppDataDirectory, "Backups");

    /// <summary>保留条数允许范围。</summary>
    public const int MinKeepCount = 1;

    public const int MaxKeepCount = 100;

    public const int DefaultKeepCount = 10;

    public BackupSettings Load()
    {
        return new BackupSettings
        {
            AutoBackup = Preferences.Default.Get(KeyAuto, true),
            KeepCount = Math.Clamp(Preferences.Default.Get(KeyKeep, 10), MinKeepCount, MaxKeepCount),
            Folder = Preferences.Default.Get(KeyFolder, string.Empty),
            WebDavUrl = Preferences.Default.Get(KeyDavUrl, string.Empty),
            WebDavUser = Preferences.Default.Get(KeyDavUser, string.Empty),
            WebDavDirectory = Preferences.Default.Get(KeyDavDir, string.Empty)
        };
    }

    public async Task SaveAsync(BackupSettings settings)
    {
        Preferences.Default.Set(KeyAuto, settings.AutoBackup);
        Preferences.Default.Set(KeyKeep, Math.Clamp(settings.KeepCount, MinKeepCount, MaxKeepCount));
        Preferences.Default.Set(KeyFolder, settings.Folder);
        Preferences.Default.Set(KeyDavUrl, settings.WebDavUrl);
        Preferences.Default.Set(KeyDavUser, settings.WebDavUser);
        Preferences.Default.Set(KeyDavDir, settings.WebDavDirectory);

        try
        {
            await SecureStorage.Default.SetAsync(KeyDavPassword, settings.WebDavPassword).ConfigureAwait(false);
            await SecureStorage.Default.SetAsync(KeyEncryptPassword, settings.EncryptPassword).ConfigureAwait(false);
        }
        catch
        {
            // SecureStorage 不可用时，口令仅在本次会话有效
        }
    }

    public async Task<BackupSettings> LoadWithSecretsAsync()
    {
        var settings = Load();

        try
        {
            settings.WebDavPassword = await SecureStorage.Default.GetAsync(KeyDavPassword).ConfigureAwait(false) ?? string.Empty;
            settings.EncryptPassword = await SecureStorage.Default.GetAsync(KeyEncryptPassword).ConfigureAwait(false) ?? string.Empty;
        }
        catch
        {
            // SecureStorage 在部分平台可能不可用，忽略即可
        }

        return settings;
    }
}
