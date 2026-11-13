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
}
