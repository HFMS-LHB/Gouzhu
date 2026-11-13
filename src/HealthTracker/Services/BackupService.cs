using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using HealthTracker.Data;
using HealthTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HealthTracker.Services;

public interface IBackupService
{
    /// <summary>当前实际使用的备份文件夹（设置的文件夹为空时用默认目录）。</summary>
    string ResolveFolder(BackupSettings settings);

    Task<string> CreateLocalBackupAsync(BackupSettings settings, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupFileInfo>> ListLocalBackupsAsync(BackupSettings settings, CancellationToken cancellationToken = default);

    Task DeleteLocalBackupAsync(string filePath, CancellationToken cancellationToken = default);

    Task RestoreLocalBackupAsync(BackupSettings settings, string filePath, CancellationToken cancellationToken = default);

    Task TestWebDavAsync(BackupSettings settings, CancellationToken cancellationToken = default);

    Task<string> UploadWebDavAsync(BackupSettings settings, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RemoteBackupInfo>> ListWebDavAsync(BackupSettings settings, CancellationToken cancellationToken = default);

    Task RestoreFromWebDavAsync(BackupSettings settings, string fileName, CancellationToken cancellationToken = default);

    Task<BackupDocument> BuildDocumentAsync(CancellationToken cancellationToken = default);

    Task ApplyDocumentAsync(BackupDocument document, CancellationToken cancellationToken = default);

    /// <summary>最近一次备份时间（本地成功或 WebDAV 成功）。</summary>
    DateTime? LastBackupAt { get; }
}

/// <summary>备份/恢复：本地 JSON 备份、数据变动自动备份、WebDAV 上传与恢复。</summary>
public sealed class BackupService : IBackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IDbContextFactory<HealthDbContext> _dbFactory;
    private readonly IBackupSettingsService _settingsService;
    private readonly IWebDavClient _webDav;

    private readonly SemaphoreSlim _autoLock = new(1, 1);
    private Timer? _debounce;
    private bool _restoring;

    public BackupService(
        IDbContextFactory<HealthDbContext> dbFactory,
        IBackupSettingsService settingsService,
        IWebDavClient webDav,
        IDataChangeNotifier notifier)
    {
        _dbFactory = dbFactory;
        _settingsService = settingsService;
        _webDav = webDav;

        notifier.Changed += (_, _) => ScheduleAutoBackup();
    }

    public DateTime? LastBackupAt
    {
        get
        {
            var raw = Preferences.Default.Get("backup.lastAt", string.Empty);
            return DateTime.TryParse(raw, out var parsed) ? parsed : null;
        }
    }

    public string ResolveFolder(BackupSettings settings)
    {
        var folder = settings.Folder?.Trim();

        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = _settingsService.DefaultFolder;
        }

        return folder;
    }

    public async Task<string> CreateLocalBackupAsync(BackupSettings settings, CancellationToken cancellationToken = default)
    {
        var document = await BuildDocumentAsync(cancellationToken).ConfigureAwait(false);
        var json = JsonSerializer.Serialize(document, JsonOptions);

        var folder = ResolveFolder(settings);
        Directory.CreateDirectory(folder);

        var fileName = $"gouzhu-backup-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        var path = Path.Combine(folder, fileName);

        await File.WriteAllTextAsync(path, json, cancellationToken).ConfigureAwait(false);

        PruneFolder(folder, Math.Max(1, settings.KeepCount));
        Preferences.Default.Set("backup.lastAt", DateTime.Now.ToString("o"));

        return path;
    }

    public Task<IReadOnlyList<BackupFileInfo>> ListLocalBackupsAsync(
        BackupSettings settings,
        CancellationToken cancellationToken = default)
    {
        var folder = ResolveFolder(settings);

        if (!Directory.Exists(folder))
        {
            return Task.FromResult<IReadOnlyList<BackupFileInfo>>(Array.Empty<BackupFileInfo>());
        }

        var files = Directory
            .EnumerateFiles(folder, "gouzhu-backup-*.json")
            .Select(path =>
            {
                var info = new FileInfo(path);
                return new BackupFileInfo
                {
                    FilePath = path,
                    FileName = info.Name,
                    CreatedAt = info.LastWriteTime,
                    Size = info.Length
                };
            })
            .OrderByDescending(x => x.CreatedAt)
            .ToList();

        return Task.FromResult<IReadOnlyList<BackupFileInfo>>(files);
    }

    public Task DeleteLocalBackupAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        return Task.CompletedTask;
    }

    public async Task RestoreLocalBackupAsync(
        BackupSettings settings,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        var raw = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        var document = DeserializeBackup(raw, settings.EncryptPassword);
        await ApplyDocumentAsync(document, cancellationToken).ConfigureAwait(false);
    }

    public async Task TestWebDavAsync(BackupSettings settings, CancellationToken cancellationToken = default)
    {
        var options = BuildWebDavOptions(settings);
        await _webDav.TestAsync(options, cancellationToken).ConfigureAwait(false);
    }

    public async Task<string> UploadWebDavAsync(BackupSettings settings, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.EncryptPassword))
        {
            throw new InvalidOperationException("请先设置 WebDAV 加密口令（备份文件会加密后上传）。");
        }

        var document = await BuildDocumentAsync(cancellationToken).ConfigureAwait(false);
        var json = JsonSerializer.Serialize(document, JsonOptions);
        var encrypted = BackupCipher.Encrypt(json, settings.EncryptPassword);

        var fileName = $"gouzhu-backup-{DateTime.Now:yyyyMMdd-HHmmss}.gzbak";
        await _webDav.UploadAsync(BuildWebDavOptions(settings), fileName, encrypted, cancellationToken)
            .ConfigureAwait(false);

        Preferences.Default.Set("backup.lastAt", DateTime.Now.ToString("o"));
        await PruneRemoteAsync(settings, cancellationToken).ConfigureAwait(false);

        return fileName;
    }

    public async Task<IReadOnlyList<RemoteBackupInfo>> ListWebDavAsync(
        BackupSettings settings,
        CancellationToken cancellationToken = default)
    {
        return await _webDav.ListAsync(BuildWebDavOptions(settings), cancellationToken).ConfigureAwait(false);
    }

    public async Task RestoreFromWebDavAsync(
        BackupSettings settings,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.EncryptPassword))
        {
            throw new InvalidOperationException("请先填写备份加密口令。");
        }

        var bytes = await _webDav.DownloadAsync(BuildWebDavOptions(settings), fileName, cancellationToken)
            .ConfigureAwait(false);

        var document = DeserializeBackup(bytes, settings.EncryptPassword);
        await ApplyDocumentAsync(document, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BackupDocument> BuildDocumentAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var groups = await db.MetricGroups.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var metrics = await db.HealthMetrics.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var records = await db.MetricRecords.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        return new BackupDocument
        {
            ExportedAt = DateTime.Now,
            AppVersion = AppInfo.Current.VersionString,
            Device = DeviceInfo.Current.Name,
            Groups = groups.Select(g => new BackupGroup
            {
                Id = g.Id,
                Name = g.Name,
                SortOrder = g.SortOrder,
                IsBuiltIn = g.IsBuiltIn
            }).ToList(),
            Metrics = metrics.Select(m => new BackupMetric
            {
                Id = m.Id,
                GroupId = m.GroupId,
                Name = m.Name,
                Unit = m.Unit,
                Type = m.Type.ToString(),
                MinNormal = m.MinNormal,
                MaxNormal = m.MaxNormal,
                MinNormal2 = m.MinNormal2,
                MaxNormal2 = m.MaxNormal2,
                Value1Label = m.Value1Label,
                Value2Label = m.Value2Label,
                CategoryOptions = m.CategoryOptions,
                ColorHex = m.ColorHex,
                IsFollowed = m.IsFollowed,
                SortOrder = m.SortOrder
            }).ToList(),
            Records = records.Select(r => new BackupRecord
            {
                Id = r.Id,
                MetricId = r.MetricId,
                RecordTime = r.RecordTime,
                Value1 = r.Value1,
                Value2 = r.Value2,
                IsPositive = r.IsPositive,
                CategoryValue = r.CategoryValue,
                Note = r.Note
            }).ToList()
        };
    }

    public async Task ApplyDocumentAsync(BackupDocument document, CancellationToken cancellationToken = default)
    {
        _restoring = true;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            db.SuppressNotifications = true;

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            db.MetricRecords.RemoveRange(db.MetricRecords);
            db.HealthMetrics.RemoveRange(db.HealthMetrics);
            db.MetricGroups.RemoveRange(db.MetricGroups);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var group in document.Groups)
            {
                db.MetricGroups.Add(new MetricGroup
                {
                    Id = string.IsNullOrWhiteSpace(group.Id) ? Guid.NewGuid().ToString("N") : group.Id,
                    Name = group.Name,
                    SortOrder = group.SortOrder,
                    IsBuiltIn = group.IsBuiltIn
                });
            }

            foreach (var metric in document.Metrics)
            {
                if (!Enum.TryParse<MetricType>(metric.Type, ignoreCase: true, out var type))
                {
                    type = MetricType.SingleNumeric;
                }

                db.HealthMetrics.Add(new HealthMetric
                {
                    Id = string.IsNullOrWhiteSpace(metric.Id) ? Guid.NewGuid().ToString("N") : metric.Id,
                    GroupId = metric.GroupId,
                    Name = metric.Name,
                    Unit = metric.Unit,
                    Type = type,
                    MinNormal = metric.MinNormal,
                    MaxNormal = metric.MaxNormal,
                    MinNormal2 = metric.MinNormal2,
                    MaxNormal2 = metric.MaxNormal2,
                    Value1Label = metric.Value1Label,
                    Value2Label = metric.Value2Label,
                    CategoryOptions = metric.CategoryOptions,
                    ColorHex = metric.ColorHex,
                    IsFollowed = metric.IsFollowed,
                    SortOrder = metric.SortOrder
                });
            }

            foreach (var record in document.Records)
            {
                db.MetricRecords.Add(new MetricRecord
                {
                    Id = string.IsNullOrWhiteSpace(record.Id) ? Guid.NewGuid().ToString("N") : record.Id,
                    MetricId = record.MetricId,
                    RecordTime = record.RecordTime,
                    Value1 = record.Value1,
                    Value2 = record.Value2,
                    IsPositive = record.IsPositive,
                    CategoryValue = record.CategoryValue,
                    Note = record.Note
                });
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _restoring = false;
        }
    }

    private static BackupDocument DeserializeBackup(byte[] raw, string encryptPassword)
    {
        var isEncrypted = raw.Length > 6 && raw[0] == (byte)'G' && raw[1] == (byte)'Z';

        var json = isEncrypted
            ? BackupCipher.Decrypt(raw, encryptPassword)
            : System.Text.Encoding.UTF8.GetString(raw);

        var document = JsonSerializer.Deserialize<BackupDocument>(json, JsonOptions);

        if (document is null)
        {
            throw new InvalidDataException("备份文件内容无法解析。");
        }

        return document;
    }

    private static void PruneFolder(string folder, int keepCount)
    {
        var files = Directory
            .EnumerateFiles(folder, "gouzhu-backup-*.json")
            .Select(path => new FileInfo(path))
            .OrderByDescending(x => x.LastWriteTime)
            .Skip(keepCount)
            .ToList();

        foreach (var file in files)
        {
            try
            {
                file.Delete();
            }
            catch
            {
                // 单个文件删除失败不影响备份
            }
        }
    }

    private async Task PruneRemoteAsync(BackupSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var files = await ListWebDavAsync(settings, cancellationToken).ConfigureAwait(false);

            foreach (var file in files.Skip(Math.Max(1, settings.KeepCount)))
            {
                await _webDav.DeleteAsync(BuildWebDavOptions(settings), file.FileName, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            // 云端清理失败不影响备份本身
        }
    }

    private static WebDavOptions BuildWebDavOptions(BackupSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.WebDavUrl))
        {
            throw new InvalidOperationException("请先填写 WebDAV 服务器地址。");
        }

        return new WebDavOptions(
            settings.WebDavUrl,
            settings.WebDavUser,
            settings.WebDavPassword,
            settings.WebDavDirectory);
    }

    /// <summary>数据变动后延迟几秒再备份，避免连续操作产生大量文件。</summary>
    private void ScheduleAutoBackup()
    {
        if (_restoring)
        {
            return;
        }

        _debounce?.Dispose();
        _debounce = new Timer(_ => _ = RunAutoBackupAsync(), null, TimeSpan.FromSeconds(3), Timeout.InfiniteTimeSpan);
    }

    private async Task RunAutoBackupAsync()
    {
        if (_restoring)
        {
            return;
        }

        if (!await _autoLock.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var settings = await _settingsService.LoadWithSecretsAsync().ConfigureAwait(false);

            if (!settings.AutoBackup)
            {
                return;
            }

            await CreateLocalBackupAsync(settings).ConfigureAwait(false);
        }
        catch
        {
            // 自动备份失败不打断正常使用
        }
        finally
        {
            _autoLock.Release();
        }
    }
}

