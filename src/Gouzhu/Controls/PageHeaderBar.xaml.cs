using System.ComponentModel;

namespace Gouzhu.Controls;

/// <summary>
/// 顶层页面统一头部栏：在抽屉模式下提供 44×44 侧边栏开关按钮，在桌面锁定侧边栏模式下自动隐藏按钮。
/// 纯视图控件，不包含业务逻辑。
/// </summary>
public partial class PageHeaderBar : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title),
        typeof(string),
        typeof(PageHeaderBar),
        string.Empty,
        propertyChanged: (bindable, _, newValue) =>
        {
            if (bindable is PageHeaderBar bar)
            {
                bar.TitleLabel.Text = newValue as string ?? string.Empty;
            }
        });

    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(
        nameof(Subtitle),
        typeof(string),
        typeof(PageHeaderBar),
        string.Empty,
        propertyChanged: (bindable, _, newValue) =>
        {
            if (bindable is PageHeaderBar bar)
            {
                var text = newValue as string ?? string.Empty;
                bar.SubtitleLabel.Text = text;
                bar.SubtitleLabel.IsVisible = !string.IsNullOrWhiteSpace(text);
            }
        });

    public static readonly BindableProperty ActionContentProperty = BindableProperty.Create(
        nameof(ActionContent),
        typeof(View),
        typeof(PageHeaderBar),
        default(View),
        propertyChanged: (bindable, _, newValue) =>
        {
            if (bindable is PageHeaderBar bar)
            {
                bar.ActionHost.Content = newValue as View;
            }
        });

    private Shell? _observedShell;

    public PageHeaderBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public View? ActionContent
    {
        get => (View?)GetValue(ActionContentProperty);
        set => SetValue(ActionContentProperty, value);
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        AttachShell(Shell.Current);
        SyncMenuButtonVisibility();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        DetachShell();
    }

    private void AttachShell(Shell? shell)
    {
        if (ReferenceEquals(_observedShell, shell))
        {
            return;
        }

        DetachShell();
        _observedShell = shell;

        if (_observedShell is not null)
        {
            _observedShell.PropertyChanged += OnShellPropertyChanged;
        }
    }

    private void DetachShell()
    {
        if (_observedShell is not null)
        {
            _observedShell.PropertyChanged -= OnShellPropertyChanged;
            _observedShell = null;
        }
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Shell.FlyoutBehavior))
        {
            SyncMenuButtonVisibility();
        }
    }

    private void SyncMenuButtonVisibility()
    {
        var behavior = Shell.Current?.FlyoutBehavior ?? FlyoutBehavior.Flyout;
        MenuButton.IsVisible = behavior != FlyoutBehavior.Locked;
    }

    private void OnMenuTapped(object? sender, TappedEventArgs e)
    {
        if (Shell.Current is { } shell)
        {
            shell.FlyoutIsPresented = !shell.FlyoutIsPresented;
        }
    }
}
