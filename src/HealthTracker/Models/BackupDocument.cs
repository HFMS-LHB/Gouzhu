namespace HealthTracker.Models;

/// <summary>
/// 备份文件的内容结构（带版本号，便于后续兼容升级）。
/// </summary>
public sealed class BackupDocument
{
    public int SchemaVersion { get; set; } = 1;

    public DateTime ExportedAt { get; set; } = DateTime.Now;

    public string AppVersion { get; set; } = string.Empty;

    public string Device { get; set; } = string.Empty;

    public List<BackupGroup> Groups { get; set; } = new();

    public List<BackupMetric> Metrics { get; set; } = new();

    public List<BackupRecord> Records { get; set; } = new();
}

public sealed class BackupGroup
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public bool IsBuiltIn { get; set; }
}

public sealed class BackupMetric
{
    public string Id { get; set; } = string.Empty;

    public string? GroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public string Type { get; set; } = "Single";

    public double? MinNormal { get; set; }

    public double? MaxNormal { get; set; }

    public double? MinNormal2 { get; set; }

    public double? MaxNormal2 { get; set; }

    public string? Value1Label { get; set; }

    public string? Value2Label { get; set; }

    public string? CategoryOptions { get; set; }

    public string ColorHex { get; set; } = "#6C4FC4";

    public bool IsFollowed { get; set; } = true;

    public int SortOrder { get; set; }
}

public sealed class BackupRecord
{
    public string Id { get; set; } = string.Empty;

    public string MetricId { get; set; } = string.Empty;

    public DateTime RecordTime { get; set; }

    public double? Value1 { get; set; }

    public double? Value2 { get; set; }

    public bool? IsPositive { get; set; }

    public string? CategoryValue { get; set; }

    public string? Note { get; set; }
}

/// <summary>本地备份文件信息。</summary>
public sealed class BackupFileInfo
{
    public required string FilePath { get; init; }

    public required string FileName { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required long Size { get; init; }

    public string SizeText => Size < 1024
        ? $"{Size} B"
        : Size < 1024 * 1024
            ? $"{Size / 1024.0:F1} KB"
            : $"{Size / 1024.0 / 1024.0:F1} MB";

    public string TimeText => CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");

    public string SummaryText => $"{TimeText} · {SizeText}";
}

/// <summary>WebDAV 上的备份文件信息。</summary>
public sealed class RemoteBackupInfo
{
    public required string FileName { get; init; }

    public required DateTime? ModifiedAt { get; init; }

    public required long Size { get; init; }

    public string TimeText => ModifiedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "-";

    public string SummaryText => $"{TimeText} · {Size / 1024.0:F1} KB";
}

