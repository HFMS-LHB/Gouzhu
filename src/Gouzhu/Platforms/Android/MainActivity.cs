using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;
using Gouzhu.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Gouzhu;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private IThemeService? _themeService;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        _themeService = IPlatformApplication.Current?.Services.GetService<IThemeService>();
        if (_themeService is not null)
        {
            _themeService.EffectiveThemeChanged += OnEffectiveThemeChanged;
            ApplySystemBarTheme(_themeService.EffectiveTheme);
        }
        else
        {
            var isNight = (Resources?.Configuration?.UiMode & UiMode.NightMask) == UiMode.NightYes;
            ApplySystemBarTheme(isNight ? AppTheme.Dark : AppTheme.Light);
        }

        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            app.PageAppearing += OnPageAppearing;
        }
    }

    protected override void OnDestroy()
    {
        if (_themeService is not null)
        {
            _themeService.EffectiveThemeChanged -= OnEffectiveThemeChanged;
        }

        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            app.PageAppearing -= OnPageAppearing;
        }

        base.OnDestroy();
    }

    private void OnPageAppearing(object? sender, Page e)
    {
        // 子页面带原生导航栏时，MAUI Shell 会重置状态栏底色；此处在每次页面显示后保持与当前明暗主题一致
        var theme = _themeService?.EffectiveTheme ?? AppTheme.Light;
        MainThread.BeginInvokeOnMainThread(() => ApplySystemBarTheme(theme));
    }

    private void OnEffectiveThemeChanged(object? sender, AppTheme theme)
    {
        MainThread.BeginInvokeOnMainThread(() => ApplySystemBarTheme(theme));
    }

    private void ApplySystemBarTheme(AppTheme theme)
    {
        var window = Window;
        if (window is null)
        {
            return;
        }

        var isDark = theme == AppTheme.Dark;
        var bgColor = isDark
            ? Android.Graphics.Color.ParseColor("#12141B")
            : Android.Graphics.Color.ParseColor("#F5F6FA");

        if (OperatingSystem.IsAndroidVersionAtLeast(21))
        {
#pragma warning disable CA1422
            window.SetStatusBarColor(bgColor);
            window.SetNavigationBarColor(bgColor);
#pragma warning restore CA1422
        }

        if (window.DecorView is not null)
        {
            var controller = WindowCompat.GetInsetsController(window, window.DecorView);
            if (controller is not null)
            {
                controller.AppearanceLightStatusBars = !isDark;
                controller.AppearanceLightNavigationBars = !isDark;
            }
        }
    }
}
