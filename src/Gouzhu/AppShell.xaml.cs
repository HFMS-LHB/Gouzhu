using Gouzhu.Services;
using Gouzhu.Views;

namespace Gouzhu;

/// <summary>
/// 应用外壳：统一采用侧边栏菜单（移动端为抽屉模式，不占用底部空间；桌面宽屏自动锁定为常驻左侧栏）。
/// 页面实例统一由 DI 容器创建，避免在 XAML 中直接 new 页面。
/// </summary>
public partial class AppShell : Shell
{
    private const double DesktopSidebarBreakpoint = 820;

    public AppShell(
        DashboardPage dashboardPage,
        MetricsPage metricsPage,
        SettingsPage settingsPage,
        INavigator navigator)
    {
        InitializeComponent();

        FooterVersionLabel.Text = $"苟住 v{AppInfo.Current.VersionString} · 本地隐私优先";

        Items.Add(new FlyoutItem
        {
            Title = "健康总览",
            Route = "dashboard",
            Items =
            {
                new ShellContent
                {
                    Title = "健康总览",
                    Route = "dashboard-home",
                    Content = dashboardPage
                }
            }
        });

        Items.Add(new FlyoutItem
        {
            Title = "指标管理",
            Route = "metrics",
            Items =
            {
                new ShellContent
                {
                    Title = "指标管理",
                    Route = "metrics-home",
                    Content = metricsPage
                }
            }
        });

        Items.Add(new FlyoutItem
        {
            Title = "设置",
            Route = "settings",
            Items =
            {
                new ShellContent
                {
                    Title = "设置",
                    Route = "settings-home",
                    Content = settingsPage
                }
            }
        });

        Items.Add(new MenuItem
        {
            Text = "备份与恢复",
            Command = new Command(async () =>
            {
                if (FlyoutBehavior != FlyoutBehavior.Locked)
                {
                    FlyoutIsPresented = false;
                }

                if (Navigation.NavigationStack.LastOrDefault() is BackupPage)
                {
                    return;
                }

                await navigator.GoToBackupAsync().ConfigureAwait(true);
            })
        });

        UpdateAdaptiveFlyout();
        SizeChanged += (_, _) => UpdateAdaptiveFlyout();
    }

    private void UpdateAdaptiveFlyout()
    {
        var isDesktop = DeviceInfo.Idiom == DeviceIdiom.Desktop;

        if (isDesktop && (Width <= 0 || Width >= DesktopSidebarBreakpoint))
        {
            FlyoutWidth = 224;
            FlyoutBehavior = FlyoutBehavior.Locked;
        }
        else
        {
            FlyoutWidth = isDesktop ? 240 : 272;
            FlyoutBehavior = FlyoutBehavior.Flyout;
        }
    }
}
