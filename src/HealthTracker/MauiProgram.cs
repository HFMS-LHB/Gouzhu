using HealthTracker.Data;
using HealthTracker.Helpers;
using HealthTracker.Services;
using HealthTracker.ViewModels;
using HealthTracker.Views;
using LiveChartsCore.SkiaSharpView.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;

namespace HealthTracker;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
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
        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "healthtracker.db3");
        builder.Services.AddDbContextFactory<HealthDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        builder.Services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();

        // ===== 业务服务 =====
        builder.Services.AddSingleton<IHealthMetricService, HealthMetricService>();
        builder.Services.AddSingleton<IMetricEvaluationService, MetricEvaluationService>();
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<INavigator, AppNavigator>();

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

            // 覆盖 WinUI 文本控件的主题资源：聚焦 / 悬停时的背景与边框都设为透明
            control.Resources["TextControlBackgroundFocused"] = transparent;
            control.Resources["TextControlBackgroundPointerOver"] = transparent;
            control.Resources["TextControlBackground"] = transparent;
            control.Resources["TextControlBorderBrushFocused"] = transparent;
            control.Resources["TextControlBorderBrushPointerOver"] = transparent;
            control.Resources["TextControlBorderBrush"] = transparent;
            control.Resources["TextControlBorderThemeThicknessFocused"] = noThickness;
            control.Resources["TextControlBorderThemeThickness"] = noThickness;

            // CalendarDatePicker / ComboBox 等自身的聚焦资源
            control.Resources["CalendarDatePickerBackground"] = transparent;
            control.Resources["CalendarDatePickerBackgroundPointerOver"] = transparent;
            control.Resources["CalendarDatePickerBackgroundFocused"] = transparent;
            control.Resources["ComboBoxBackground"] = transparent;
            control.Resources["ComboBoxBackgroundPointerOver"] = transparent;
            control.Resources["ComboBoxBackgroundFocused"] = transparent;
        }
#endif
    }
}
