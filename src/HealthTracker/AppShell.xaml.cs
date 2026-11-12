using HealthTracker.Views;

namespace HealthTracker;

/// <summary>
/// 应用外壳：Windows 上为顶部标签页，移动端为底部标签页。
/// 页面实例统一由 DI 容器创建，避免在 XAML 中直接 new 页面。
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(DashboardPage dashboardPage, MetricsPage metricsPage, SettingsPage settingsPage)
    {
        InitializeComponent();

        Items.Add(new TabBar
        {
            Items =
            {
                new ShellContent
                {
                    Title = "健康",
                    Route = "dashboard",
                    Content = dashboardPage
                },
                new ShellContent
                {
                    Title = "指标",
                    Route = "metrics",
                    Content = metricsPage
                },
                new ShellContent
                {
                    Title = "设置",
                    Route = "settings",
                    Content = settingsPage
                }
            }
        });
    }
}
