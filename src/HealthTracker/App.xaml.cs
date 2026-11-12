using HealthTracker.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HealthTracker;

public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly IThemeService _themeService;

    public App(IServiceProvider services, IThemeService themeService)
    {
        InitializeComponent();

        _services = services;
        _themeService = themeService;

        // 恢复用户上次选择的明暗主题（默认跟随系统）
        _themeService.Initialize();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // AppShell 必须在这里解析：确保 App.xaml 中的全局资源（颜色/样式）已经加载，
        // 否则页面 XAML 解析时会找不到 StaticResource。
        var shell = _services.GetRequiredService<AppShell>();

        return new Window(shell)
        {
            Title = "健康记录",
            Width = 780,
            Height = 660,
            MinimumWidth = 420,
            MinimumHeight = 560
        };
    }
}
