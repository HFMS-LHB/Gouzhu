using Gouzhu.Data;
using Gouzhu.Helpers;
using Gouzhu.Services;
using Gouzhu.Services.Updates;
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

        RemoveNativeInputChrome();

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

        // ===== 应用内自动更新 =====
        var updateSettingsPath = Path.Combine(FileSystem.AppDataDirectory, "update-settings.json");
        var updateCacheDir = Path.Combine(FileSystem.CacheDirectory, "updates");
        builder.Services.AddSingleton<IAppUpdateSettingsStore>(_ => new AppUpdateSettingsStore(updateSettingsPath));
        builder.Services.AddSingleton<IAppUpdateService>(_ => new AppUpdateService(updateCacheDir));
        builder.Services.AddSingleton<IAppUpdateInstaller, PlatformAppUpdateInstaller>();
        builder.Services.AddSingleton<AppUpdateCoordinator>();

        // ===== 侧边栏一级独立页面（常驻） =====
        builder.Services.AddSingleton<DashboardViewModel>();
        builder.Services.AddSingleton<MetricsViewModel>();
        builder.Services.AddSingleton<BackupViewModel>();
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton<DashboardPage>();
        builder.Services.AddSingleton<MetricsPage>();
        builder.Services.AddSingleton<BackupPage>();
        builder.Services.AddSingleton<SettingsPage>();

        // ===== 二级导航页面（每次进入重新创建） =====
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
    /// 页面统一用 InputBorder 提供圆角输入框底色与描边：
    /// - Windows 端去掉 WinUI 原生边框，同时保留品牌色键盘焦点框；
    /// - Android 端去掉 EditText 默认底部分割线，避免与外层圆角框视觉冲突。
    /// </summary>
    private static void RemoveNativeInputChrome()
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

            // 保留键盘导航时的可见焦点框（仅键盘 Tab 聚焦时显示），并统一为品牌色，兼顾无障碍与视觉整洁
            control.UseSystemFocusVisuals = true;
            control.FocusVisualPrimaryBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Windows.UI.Color.FromArgb(255, 108, 79, 196));
            control.FocusVisualPrimaryThickness = new Microsoft.UI.Xaml.Thickness(1.5);
            control.FocusVisualSecondaryThickness = noThickness;
        }
#elif ANDROID
        var transparentTint = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);

        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoNativeUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = transparentTint);

        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoNativeUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = transparentTint);

        Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("NoNativeUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = transparentTint);

        Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping("NoNativeUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = transparentTint);
#endif
    }
}
