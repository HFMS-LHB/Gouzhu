using Gouzhu.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Gouzhu;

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

        var window = new Window(shell)
        {
            Title = "苟住",
            Width = 980,
            Height = 700,
            MinimumWidth = 420,
            MinimumHeight = 560
        };

#if WINDOWS
        Microsoft.UI.Xaml.Window? hookedWindow = null;

        void AttachNativeWindow()
        {
            if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
            {
                return;
            }

            if (!ReferenceEquals(hookedWindow, nativeWindow))
            {
                hookedWindow = nativeWindow;
                nativeWindow.Activated += (_, _) =>
                    ApplyWindowsTitleBarTheme(nativeWindow, _themeService.EffectiveTheme);

                if (nativeWindow.Content is Microsoft.UI.Xaml.FrameworkElement root)
                {
                    root.Loaded += (_, _) =>
                        ApplyWindowsTitleBarTheme(nativeWindow, _themeService.EffectiveTheme);
                }
            }

            ApplyWindowsTitleBarTheme(nativeWindow, _themeService.EffectiveTheme);
            nativeWindow.DispatcherQueue?.TryEnqueue(() =>
                ApplyWindowsTitleBarTheme(nativeWindow, _themeService.EffectiveTheme));
        }

        window.HandlerChanged += (_, _) => AttachNativeWindow();
        _themeService.EffectiveThemeChanged += (_, theme) =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
                {
                    ApplyWindowsTitleBarTheme(nativeWindow, theme);
                    nativeWindow.DispatcherQueue?.TryEnqueue(() =>
                        ApplyWindowsTitleBarTheme(nativeWindow, _themeService.EffectiveTheme));
                }
            });
#endif

        return window;
    }

#if WINDOWS
    /// <summary>
    /// 统一 Windows 窗口标题栏、系统按钮、标题文字与侧边栏底色的明暗配色，
    /// 消除标题栏左右分色、透底灰带以及深色模式下的纯黑块，随明暗主题即时切换。
    /// </summary>
    private static void ApplyWindowsTitleBarTheme(Microsoft.UI.Xaml.Window nativeWindow, AppTheme theme)
    {
        try
        {
            var isDark = theme == AppTheme.Dark;

            var barBg = isDark
                ? global::Windows.UI.Color.FromArgb(255, 0x17, 0x1A, 0x23)
                : global::Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF);
            var fg = isDark
                ? global::Windows.UI.Color.FromArgb(255, 0xF3, 0xF4, 0xF8)
                : global::Windows.UI.Color.FromArgb(255, 0x1A, 0x1D, 0x2B);
            var inactiveFg = isDark
                ? global::Windows.UI.Color.FromArgb(255, 0x8F, 0x97, 0xAB)
                : global::Windows.UI.Color.FromArgb(255, 0x6D, 0x74, 0x8B);
            var hoverBg = isDark
                ? global::Windows.UI.Color.FromArgb(255, 0x25, 0x29, 0x38)
                : global::Windows.UI.Color.FromArgb(255, 0xF2, 0xF0, 0xFA);
            var pressedBg = isDark
                ? global::Windows.UI.Color.FromArgb(255, 0x2D, 0x32, 0x44)
                : global::Windows.UI.Color.FromArgb(255, 0xE5, 0xE8, 0xF0);

            var appWindow = nativeWindow.AppWindow;
            if (appWindow is not null && Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            {
                var titleBar = appWindow.TitleBar;
                titleBar.BackgroundColor = barBg;
                titleBar.InactiveBackgroundColor = barBg;
                titleBar.ForegroundColor = fg;
                titleBar.InactiveForegroundColor = inactiveFg;

                // 使用不透明纯色填充系统按钮区，避免底层窗口默认灰带透出
                titleBar.ButtonBackgroundColor = barBg;
                titleBar.ButtonInactiveBackgroundColor = barBg;
                titleBar.ButtonForegroundColor = fg;
                titleBar.ButtonInactiveForegroundColor = inactiveFg;
                titleBar.ButtonHoverBackgroundColor = hoverBg;
                titleBar.ButtonHoverForegroundColor = fg;
                titleBar.ButtonPressedBackgroundColor = pressedBg;
                titleBar.ButtonPressedForegroundColor = fg;
            }

            if (nativeWindow.Content is Microsoft.UI.Xaml.FrameworkElement root)
            {
                root.RequestedTheme = isDark
                    ? Microsoft.UI.Xaml.ElementTheme.Dark
                    : Microsoft.UI.Xaml.ElementTheme.Light;

                var bgBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(barBg);
                var fgBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(fg);
                ApplyBackground(root, bgBrush);

                if (root.FindName("AppTitleBar") is Microsoft.UI.Xaml.DependencyObject namedTitleBar)
                {
                    ApplyBackground(namedTitleBar, bgBrush);
                }

                SyncChromeVisualTree(root, bgBrush, fgBrush, maxDepth: 14);
            }
        }
        catch
        {
            // 不支持自定义标题栏的系统静默回退默认外观
        }
    }

    private static void SyncChromeVisualTree(
        Microsoft.UI.Xaml.DependencyObject current,
        Microsoft.UI.Xaml.Media.Brush bgBrush,
        Microsoft.UI.Xaml.Media.Brush fgBrush,
        int maxDepth)
    {
        if (maxDepth <= 0)
        {
            return;
        }

        var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(current);
        for (var i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(current, i);

            if (child is Microsoft.UI.Xaml.Controls.SplitView splitView
                && string.Equals(splitView.Name, "RootSplitView", StringComparison.Ordinal))
            {
                splitView.PaneBackground = bgBrush;
            }

            if (child is Microsoft.UI.Xaml.FrameworkElement fe)
            {
                if (fe.Name.Contains("TitleBar", StringComparison.OrdinalIgnoreCase))
                {
                    ApplyBackground(fe, bgBrush);
                    if (fe is Microsoft.UI.Xaml.Controls.Control ctrl)
                    {
                        ctrl.Foreground = fgBrush;
                    }
                }
                else if (string.Equals(fe.Name, "AppTitle", StringComparison.Ordinal)
                    && fe is Microsoft.UI.Xaml.Controls.TextBlock titleText)
                {
                    titleText.Foreground = fgBrush;
                }
                else if (string.Equals(fe.Name, "PaneRoot", StringComparison.Ordinal)
                    || string.Equals(fe.Name, "PaneContentGrid", StringComparison.Ordinal)
                    || string.Equals(fe.Name, "PaneCustomContentBorder", StringComparison.Ordinal)
                    || string.Equals(fe.Name, "NavigationViewBackButton", StringComparison.Ordinal))
                {
                    if (string.Equals(fe.Name, "NavigationViewBackButton", StringComparison.Ordinal))
                    {
                        if (fe is Microsoft.UI.Xaml.Controls.Control backBtn)
                        {
                            backBtn.Foreground = fgBrush;
                        }
                    }
                    else
                    {
                        ApplyBackground(fe, bgBrush);
                    }
                }
            }

            SyncChromeVisualTree(child, bgBrush, fgBrush, maxDepth - 1);
        }
    }

    private static void ApplyBackground(
        Microsoft.UI.Xaml.DependencyObject element,
        Microsoft.UI.Xaml.Media.Brush brush)
    {
        switch (element)
        {
            case Microsoft.UI.Xaml.Controls.Panel panel:
                panel.Background = brush;
                break;
            case Microsoft.UI.Xaml.Controls.Border border:
                border.Background = brush;
                break;
            case Microsoft.UI.Xaml.Controls.Control control:
                control.Background = brush;
                break;
        }
    }
#endif
}
