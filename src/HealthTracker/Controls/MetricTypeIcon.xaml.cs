using HealthTracker.Helpers;
using HealthTracker.Models;

namespace HealthTracker.Controls;

/// <summary>
/// 指标类型图标（纯视图控件）：按指标类型切换折线 / 心形 / 水滴 / 档位图标，并按指标主题色着色。
/// 仅包含视图逻辑，不涉及业务规则。
/// </summary>
public partial class MetricTypeIcon : ContentView
{
    public static readonly BindableProperty MetricTypeProperty = BindableProperty.Create(
        nameof(MetricType),
        typeof(MetricType),
        typeof(MetricTypeIcon),
        MetricType.SingleNumeric,
        propertyChanged: OnMetricTypeChanged);

    public static readonly BindableProperty AccentColorProperty = BindableProperty.Create(
        nameof(AccentColor),
        typeof(Color),
        typeof(MetricTypeIcon),
        Color.FromArgb(ColorHelper.DefaultAccent),
        propertyChanged: OnAccentColorChanged);

    public MetricTypeIcon()
    {
        InitializeComponent();
        UpdateIcon();
        UpdateColors();
    }

    public MetricType MetricType
    {
        get => (MetricType)GetValue(MetricTypeProperty);
        set => SetValue(MetricTypeProperty, value);
    }

    public Color AccentColor
    {
        get => (Color)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    private static void OnMetricTypeChanged(BindableObject bindable, object oldValue, object newValue)
    {
        ((MetricTypeIcon)bindable).UpdateIcon();
    }

    private static void OnAccentColorChanged(BindableObject bindable, object oldValue, object newValue)
    {
        ((MetricTypeIcon)bindable).UpdateColors();
    }

    private void UpdateIcon()
    {
        if (SinglePath is null)
        {
            return;
        }

        SinglePath.IsVisible = MetricType == MetricType.SingleNumeric;
        DualPath.IsVisible = MetricType == MetricType.DualNumeric;
        BooleanPath.IsVisible = MetricType == MetricType.Boolean;
        CategoricalPath.IsVisible = MetricType == MetricType.Categorical;
    }

    private void UpdateColors()
    {
        if (Chip is null)
        {
            return;
        }

        Chip.BackgroundColor = AccentColor.WithAlpha(0.14f);

        SinglePath.Stroke = new SolidColorBrush(AccentColor);
        DualPath.Fill = new SolidColorBrush(AccentColor);
        BooleanPath.Fill = new SolidColorBrush(AccentColor);
        CategoricalPath.Stroke = new SolidColorBrush(AccentColor);
    }
}
