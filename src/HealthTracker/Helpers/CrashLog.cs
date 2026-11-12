using System.Text;

namespace HealthTracker.Helpers;

/// <summary>
/// 启动期异常记录：把未处理异常写入临时目录，便于排查桌面端启动失败。
/// </summary>
public static class CrashLog
{
    private static readonly object Gate = new();

    public static string FilePath { get; } =
        Path.Combine(Path.GetTempPath(), "healthtracker-crash.log");

    public static void Write(Exception? exception, string? context = null)
    {
        if (exception is null)
        {
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {context} ===");
            sb.AppendLine(exception.ToString());
            sb.AppendLine();

            lock (Gate)
            {
                File.AppendAllText(FilePath, sb.ToString());
            }
        }
        catch
        {
            // 记录失败不应再抛出异常
        }
    }
}
