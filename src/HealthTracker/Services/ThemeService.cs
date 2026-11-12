namespace HealthTracker.Services;

/// <summary>应用主题模式。</summary>
public enum ThemeMode
{
    /// <summary>跟随系统。</summary>
    System = 0,

    /// <summary>浅色。</summary>
    Light = 1,

    /// <summary>深色。</summary>
    Dark = 2
}

/// <summary>
/// 明暗主题服务：支持浅色 / 深色 / 跟随系统，并持久化用户选择。
/// </summary>
public interface IThemeService
{
    ThemeMode Current { get; }

    /// <summary>当前实际生效的主题（System 模式下等于系统主题）。</summary>
    AppTheme EffectiveTheme { get; }

    /// <summary>主题发生变化（含系统主题变化）。</summary>
    event EventHandler<AppTheme>? EffectiveThemeChanged;

    /// <summary>启动时恢复上次保存的主题设置。</summary>
    void Initialize();

    /// <summary>切换主题模式并立即生效。</summary>
    void Apply(ThemeMode mode);
}

public class ThemeService : IThemeService
{
    private const string PreferenceKey = "app_theme_mode";

    public ThemeMode Current { get; private set; } = ThemeMode.System;

    public AppTheme EffectiveTheme =>
        Current switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => Application.Current?.RequestedTheme ?? AppTheme.Light
        };

    public event EventHandler<AppTheme>? EffectiveThemeChanged;

    public void Initialize()
    {
        var stored = Preferences.Default.Get(PreferenceKey, (int)ThemeMode.System);
        Current = Enum.IsDefined(typeof(ThemeMode), stored) ? (ThemeMode)stored : ThemeMode.System;

        ApplyToApplication();

        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged += OnRequestedThemeChanged;
        }
    }

    public void Apply(ThemeMode mode)
    {
        Current = mode;
        Preferences.Default.Set(PreferenceKey, (int)mode);
        ApplyToApplication();
        EffectiveThemeChanged?.Invoke(this, EffectiveTheme);
    }

    private void ApplyToApplication()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        app.UserAppTheme = Current switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        if (Current == ThemeMode.System)
        {
            EffectiveThemeChanged?.Invoke(this, e.RequestedTheme);
        }
    }
}
