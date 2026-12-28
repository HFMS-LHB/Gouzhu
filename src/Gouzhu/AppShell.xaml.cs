using Gouzhu.Services;
using Gouzhu.Views;

namespace Gouzhu;

/// <summary>
/// 应用外壳：统一采用侧边栏菜单（4 个平等的一级独立页面：健康总览 / 指标管理 / 备份与恢复 / 设置）。
/// 移动端为抽屉模式，不占用底部空间；桌面宽屏自动锁定为常驻左侧栏。
/// 首次加载后静默触发启动更新检测（24 小时节流）。
/// </summary>
public partial class AppShell : Shell
{
    private const double DesktopSidebarBreakpoint = 820;
    private readonly AppUpdateCoordinator _updateCoordinator;

    public AppShell(
        DashboardPage dashboardPage,
        MetricsPage metricsPage,
        BackupPage backupPage,
        SettingsPage settingsPage,
        AppUpdateCoordinator updateCoordinator)
    {
        _updateCoordinator = updateCoordinator;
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
            Title = "备份与恢复",
            Route = "backup",
            Items =
            {
                new ShellContent
                {
                    Title = "备份与恢复",
                    Route = "backup-home",
                    Content = backupPage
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

        UpdateAdaptiveFlyout();
        SizeChanged += (_, _) => UpdateAdaptiveFlyout();
        Loaded += OnShellLoaded;
    }

    private void OnShellLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnShellLoaded;
        _ = _updateCoordinator.TryStartupCheckAsync();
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
