using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Helpers;
using HealthTracker.Models;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>可选的主题色。</summary>
public partial class ColorOptionViewModel : ObservableObject
{
    public ColorOptionViewModel(string hex)
    {
        Hex = hex;
        Color = ColorHelper.FromHex(hex);
    }

    public string Hex { get; }

    public Color Color { get; }

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// 新建 / 编辑健康指标。
/// </summary>
public partial class MetricEditViewModel : ObservableObject
{
    private static readonly string[] PaletteHex =
    {
        "#6C4FC4", "#3D7EFF", "#0F9D86", "#38B77A", "#F59E0B", "#E5484D", "#DB2777", "#64748B"
    };

    private readonly IHealthMetricService _metricService;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    private HealthMetric? _existing;

    public MetricEditViewModel(
        IHealthMetricService metricService,
        INavigator navigator,
        IDialogService dialogService)
    {
        _metricService = metricService;
        _navigator = navigator;
        _dialogService = dialogService;

        foreach (var hex in PaletteHex)
        {
            Palette.Add(new ColorOptionViewModel(hex));
        }

        UpdatePaletteSelection();
    }

    public ObservableCollection<ColorOptionViewModel> Palette { get; } = new();

    [ObservableProperty]
    private string _pageTitle = "新建指标";

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _unit = string.Empty;

    [ObservableProperty]
    private MetricType _metricType = MetricType.SingleNumeric;

    [ObservableProperty]
    private bool _isNumericType = true;

    [ObservableProperty]
    private bool _isSingleType = true;

    [ObservableProperty]
    private bool _isDualType;

    [ObservableProperty]
    private bool _isBooleanType;

    [ObservableProperty]
    private string _minNormalText = string.Empty;

    [ObservableProperty]
    private string _maxNormalText = string.Empty;

    [ObservableProperty]
    private string _minNormal2Text = string.Empty;

    [ObservableProperty]
    private string _maxNormal2Text = string.Empty;

    [ObservableProperty]
    private string _value1Label = string.Empty;

    [ObservableProperty]
    private string _value2Label = string.Empty;

    [ObservableProperty]
    private string _selectedColorHex = ColorHelper.DefaultAccent;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private bool _isBusy;

    public async Task InitializeAsync(string? metricId)
    {
        if (string.IsNullOrWhiteSpace(metricId))
        {
            _existing = null;
            IsEditing = false;
            PageTitle = "新建指标";
            ApplyColor(ColorHelper.DefaultAccent);
            return;
        }

        var metric = await _metricService.GetMetricAsync(metricId).ConfigureAwait(true);
        if (metric is null)
        {
            return;
        }

        _existing = metric;
        IsEditing = true;
        PageTitle = "编辑指标";

        Name = metric.Name;
        Unit = metric.Unit;
        MetricType = metric.Type;
        MinNormalText = Format(metric.MinNormal);
        MaxNormalText = Format(metric.MaxNormal);
        MinNormal2Text = Format(metric.MinNormal2);
        MaxNormal2Text = Format(metric.MaxNormal2);
        Value1Label = metric.Value1Label ?? string.Empty;
        Value2Label = metric.Value2Label ?? string.Empty;
        ApplyColor(metric.ColorHex);
    }

    private static string Format(double? value) => value.HasValue ? value.Value.ToString("0.##") : string.Empty;

    partial void OnMetricTypeChanged(MetricType value)
    {
        IsNumericType = value is MetricType.SingleNumeric or MetricType.DualNumeric;
        IsSingleType = value == MetricType.SingleNumeric;
        IsDualType = value == MetricType.DualNumeric;
        IsBooleanType = value == MetricType.Boolean;
    }

    [RelayCommand]
    private void SelectType(string? type)
    {
        MetricType = type switch
        {
            nameof(MetricType.DualNumeric) => MetricType.DualNumeric,
            nameof(MetricType.Boolean) => MetricType.Boolean,
            _ => MetricType.SingleNumeric
        };
    }

    [RelayCommand]
    private void SelectColor(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
        {
            ApplyColor(hex);
        }
    }

    private void ApplyColor(string hex)
    {
        SelectedColorHex = hex;
        UpdatePaletteSelection();
    }

    private void UpdatePaletteSelection()
    {
        foreach (var option in Palette)
        {
            option.IsSelected = string.Equals(option.Hex, SelectedColorHex, StringComparison.OrdinalIgnoreCase);
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var error = Validate(out var min, out var max, out var min2, out var max2);
        if (error is not null)
        {
            ValidationMessage = error;
            HasValidationError = true;
            return;
        }

        HasValidationError = false;
        ValidationMessage = string.Empty;
        IsBusy = true;

        try
        {
            var metric = _existing?.Clone() ?? new HealthMetric { Id = Guid.NewGuid().ToString() };

            metric.Name = Name.Trim();
            metric.Unit = Unit.Trim();
            metric.Type = MetricType;
            metric.ColorHex = SelectedColorHex;
            metric.Value1Label = string.IsNullOrWhiteSpace(Value1Label) ? null : Value1Label.Trim();
            metric.Value2Label = string.IsNullOrWhiteSpace(Value2Label) ? null : Value2Label.Trim();

            metric.MinNormal = IsNumericType ? min : null;
            metric.MaxNormal = IsNumericType ? max : null;
            metric.MinNormal2 = IsDualType ? min2 : null;
            metric.MaxNormal2 = IsDualType ? max2 : null;

            await _metricService.SaveMetricAsync(metric).ConfigureAwait(true);
            await _navigator.GoBackAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_existing is null)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync("删除指标", $"确定删除「{_existing.Name}」及其所有记录吗？此操作不可恢复。", "删除", "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        await _metricService.DeleteMetricAsync(_existing.Id).ConfigureAwait(true);
        await _navigator.GoBackAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private Task CancelAsync() => _navigator.GoBackAsync();

    private string? Validate(out double? min, out double? max, out double? min2, out double? max2)
    {
        min = max = min2 = max2 = null;

        if (string.IsNullOrWhiteSpace(Name))
        {
            return "请填写指标名称";
        }

        if (!IsNumericType)
        {
            return null;
        }

        if (!TryParse(MinNormalText, out min, out var minError))
        {
            return $"正常范围最小值格式不正确：{minError}";
        }

        if (!TryParse(MaxNormalText, out max, out var maxError))
        {
            return $"正常范围最大值格式不正确：{maxError}";
        }

        if (min.HasValue && max.HasValue && min.Value > max.Value)
        {
            return "正常范围的最小值不能大于最大值";
        }

        if (!IsDualType)
        {
            return null;
        }

        if (!TryParse(MinNormal2Text, out min2, out var min2Error))
        {
            return $"第二个数值的正常范围最小值格式不正确：{min2Error}";
        }

        if (!TryParse(MaxNormal2Text, out max2, out var max2Error))
        {
            return $"第二个数值的正常范围最大值格式不正确：{max2Error}";
        }

        if (min2.HasValue && max2.HasValue && min2.Value > max2.Value)
        {
            return "第二个数值的最小值不能大于最大值";
        }

        return null;
    }

    private static bool TryParse(string text, out double? value, out string? error)
    {
        value = null;
        error = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        const NumberStyles styles = NumberStyles.Float;

        if (double.TryParse(text.Trim(), styles, CultureInfo.CurrentCulture, out var parsed)
            || double.TryParse(text.Trim(), styles, CultureInfo.InvariantCulture, out parsed))
        {
            value = parsed;
            return true;
        }

        error = "请输入数字";
        return false;
    }
}
