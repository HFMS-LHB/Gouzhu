using Gouzhu.Data;
using Gouzhu.Helpers;
using Gouzhu.Services;
using Gouzhu.ViewModels;
using Gouzhu.Views;
using LiveChartsCore.SkiaSharpView.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;

namespace Gouzhu;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MigrateLegacyWindowsData();

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            CrashLog.Write(e.ExceptionObject as Exception, "AppDomain.UnhandledException");

        TaskScheduler.UnobservedTaskException += (_, e) =>
            CrashLog.Write(e.Exception, "TaskScheduler.UnobservedTaskException");

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            // SkiaSharp 提供图表渲染所需的 SKCanvasView 处理器
            .UseSkiaSharp()
            .UseLiveCharts()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        RemoveWindowsInputBorders();

        // ===== 数据层（EF Core + SQLite） =====
        MigrateLegacyDatabaseFile();
        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "gouzhu.db3");
        builder.Services.AddDbContextFactory<HealthDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        builder.Services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();

        // ===== 业务服务 =====
        builder.Services.AddSingleton<IHealthMetricService, HealthMetricService>();
        builder.Services.AddSingleton<IMetricEvaluationService, MetricEvaluationService>();
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<INavigator, AppNavigator>();
        builder.Services.AddSingleton<IDataChangeNotifier, DataChangeNotifier>();
        builder.Services.AddSingleton<IWebDavClient, WebDavClient>();
        builder.Services.AddSingleton<IBackupSettingsService, BackupSettingsService>();
        builder.Services.AddSingleton<IBackupService, BackupService>();

        // ===== 标签页（常驻） =====
        builder.Services.AddSingleton<DashboardViewModel>();
        builder.Services.AddSingleton<MetricsViewModel>();
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton<DashboardPage>();
        builder.Services.AddSingleton<MetricsPage>();
        builder.Services.AddSingleton<SettingsPage>();

        // ===== 导航页面（每次进入重新创建） =====
        builder.Services.AddTransient<MetricDetailViewModel>();
        builder.Services.AddTransient<MetricDetailPage>();
        builder.Services.AddTransient<MetricEditViewModel>();
        builder.Services.AddTransient<MetricEditPage>();
        builder.Services.AddTransient<RecordEntryViewModel>();
        builder.Services.AddTransient<RecordEntryPage>();
        builder.Services.AddTransient<GroupMetricsViewModel>();
        builder.Services.AddTransient<MetricsGroupPage>();
        builder.Services.AddTransient<GroupManageViewModel>();
        builder.Services.AddTransient<GroupManagePage>();
        builder.Services.AddTransient<BackupViewModel>();
        builder.Services.AddTransient<BackupPage>();

        builder.Services.AddSingleton<AppShell>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // 建库 + 首次运行写入示例数据
        var initializer = app.Services.GetRequiredService<IDatabaseInitializer>();
        initializer.InitializeAsync().GetAwaiter().GetResult();

        return app;
    }

    /// <summary>
    /// 同一数据目录下若存在旧版数据库文件 healthtracker.db3（且尚未生成 gouzhu.db3），自动迁移为新文件名。
    /// </summary>
    private static void MigrateLegacyDatabaseFile()
    {
        try
        {
            var appData = FileSystem.AppDataDirectory;
            var newDb = Path.Combine(appData, "gouzhu.db3");
            var oldDb = Path.Combine(appData, "healthtracker.db3");

            if (File.Exists(newDb) || !File.Exists(oldDb))
            {
                return;
            }

            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var source = Path.Combine(appData, $"healthtracker.db3{suffix}");
                var target = Path.Combine(appData, $"gouzhu.db3{suffix}");

                if (File.Exists(source) && !File.Exists(target))
                {
                    File.Move(source, target);
                }
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "MigrateLegacyDatabaseFile");
        }
    }

    /// <summary>
    /// Windows 端未打包模式的数据目录由发布者名与 ApplicationId 决定：
    /// 旧版可能位于 %LOCALAPPDATA%\Gouzhu\com.healthtracker.app 或更早的 User Name\com.healthtracker.app，
    /// 改名为 com.gouzhu.app / gouzhu.db3 后，首次启动自动迁移旧数据库与设置，避免用户数据丢失。
    /// </summary>
    private static void MigrateLegacyWindowsData()
    {
#if WINDOWS
        try
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var newRoot = Path.Combine(local, "Gouzhu", "com.gouzhu.app");
            var legacyRoots = new[]
            {
                Path.Combine(local, "Gouzhu", "com.healthtracker.app"),
                Path.Combine(local, "User Name", "com.healthtracker.app")
            };

            foreach (var legacyRoot in legacyRoots)
            {
                if (!Directory.Exists(legacyRoot))
                {
                    continue;
                }

                var newDb = Path.Combine(newRoot, "Data", "gouzhu.db3");

                if (!File.Exists(newDb))
                {
                    Directory.CreateDirectory(Path.Combine(newRoot, "Data"));

                    foreach (var suffix in new[] { "", "-wal", "-shm" })
                    {
                        var source = Path.Combine(legacyRoot, "Data", $"healthtracker.db3{suffix}");
                        var target = Path.Combine(newRoot, "Data", $"gouzhu.db3{suffix}");

                        if (File.Exists(source) && !File.Exists(target))
                        {
                            File.Copy(source, target, overwrite: false);
                        }
                    }
                }

                Directory.CreateDirectory(Path.Combine(newRoot, "Settings"));

                foreach (var name in new[] { "preferences.dat", "securestorage.dat" })
                {
                    var source = Path.Combine(legacyRoot, "Settings", name);
                    var target = Path.Combine(newRoot, "Settings", name);

                    if (File.Exists(source) && !File.Exists(target))
                    {
                        File.Copy(source, target, overwrite: false);
                    }
                }

                // 迁移完成后清掉旧的应用目录（同级的其他应用目录不动）
                try
                {
                    Directory.Delete(legacyRoot, recursive: true);
                }
                catch
                {
                    // 删除失败不影响使用
                }
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "MigrateLegacyWindowsData");
        }
#endif
    }

    /// <summary>
    /// WinUI 的 TextBox / CalendarDatePicker 等控件自带边框、下划线与聚焦态背景，
    /// 而页面统一用 Border 包裹输入框；这里去掉原生边框与聚焦高亮，保持与 Android 端一致的观感。
    /// </summary>
    private static void RemoveWindowsInputBorders()
    {
#if WINDOWS
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoNativeBorder", (handler, _) =>
            RemoveNativeChrome(handler.PlatformView));

        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoNativeBorder", (handler, _) =>
            RemoveNativeChrome(handler.PlatformView));

        Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("NoNativeBorder", (handler, _) =>
            RemoveNativeChrome(handler.PlatformView));

        Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping("NoNativeBorder", (handler, _) =>
            RemoveNativeChrome(handler.PlatformView));

        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("NoNativeBorder", (handler, _) =>
            RemoveNativeChrome(handler.PlatformView));

        static void RemoveNativeChrome(Microsoft.UI.Xaml.Controls.Control control)
        {
            var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            var noThickness = new Microsoft.UI.Xaml.Thickness(0);

            control.BorderThickness = noThickness;
            control.Background = transparent;

            // 去掉聚焦时的系统焦点框（否则会看到一圈半透明/虚线框）
            control.UseSystemFocusVisuals = false;
            control.FocusVisualPrimaryThickness = noThickness;
            control.FocusVisualSecondaryThickness = noThickness;
        }
#endif
    }
}
