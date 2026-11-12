using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HealthTracker.Models;
using HealthTracker.Services;

namespace HealthTracker.ViewModels;

/// <summary>记录页里的一个档位选项。</summary>
public partial class CategoryChoiceViewModel : ObservableObject
{
    public CategoryChoiceViewModel(MetricCategory category)
    {
        Label = category.Label;
        IsAbnormal = category.IsAbnormal;
    }

    public string Label { get; }

    public bool IsAbnormal { get; }

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// 记录一条指标数据：根据指标类型动态渲染输入表单。
/// </summary>
public partial class RecordEntryViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly INavigator _navigator;

    private HealthMetric? _metric;

    public RecordEntryViewModel(IHealthMetricService metricService, INavigator navigator)
    {
        _metricService = metricService;
        _navigator = navigator;
    }

    public ObservableCollection<CategoryChoiceViewModel> Categories { get; } = new();

    [ObservableProperty]
    private string _title = "记录数据";

    [ObservableProperty]
    private string _metricName = string.Empty;

    [ObservableProperty]
    private string _unitText = string.Empty;

    [ObservableProperty]
    private string _primaryLabel = "数值";

    [ObservableProperty]
    private string _secondaryLabel = "数值2";

    [ObservableProperty]
    private string _primaryValueText = string.Empty;

    [ObservableProperty]
    private string _secondaryValueText = string.Empty;

    [ObservableProperty]
    private bool _isDual;

    [ObservableProperty]
    private bool _isBoolean;

    [ObservableProperty]
    private bool _isCategorical;

    [ObservableProperty]
    private bool _isNumeric = true;

    [ObservableProperty]
    private bool _isPositive;

    [ObservableProperty]
    private string? _selectedCategoryLabel;

    [ObservableProperty]
    private DateTime _recordDate = DateTime.Today;

    [ObservableProperty]
    private TimeSpan _recordTime = DateTime.Now.TimeOfDay;

    [ObservableProperty]
    private string _note = string.Empty;

    [ObservableProperty]
    private string _rangeHint = string.Empty;

    [ObservableProperty]
    private string _unitHint = string.Empty;

    [ObservableProperty]
    private bool _hasUnitHint;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>阴性选中状态（与 IsPositive 互斥）。</summary>
    public bool IsNegative => !IsPositive;

    partial void OnIsPositiveChanged(bool value) => OnPropertyChanged(nameof(IsNegative));

    public async Task InitializeAsync(string metricId)
    {
        var metric = await _metricService.GetMetricAsync(metricId).ConfigureAwait(true);
        if (metric is null)
        {
            return;
        }

        _metric = metric;

        MetricName = metric.Name;
        Title = $"记录{metric.Name}";
        UnitText = metric.Unit;
        UnitHint = string.IsNullOrWhiteSpace(metric.Unit) ? string.Empty : $"单位：{metric.Unit}";
        HasUnitHint = !string.IsNullOrWhiteSpace(UnitHint);
        PrimaryLabel = metric.PrimaryLabel;
        SecondaryLabel = metric.SecondaryLabel;
        IsDual = metric.Type == MetricType.DualNumeric;
        IsBoolean = metric.Type == MetricType.Boolean;
        IsCategorical = metric.Type == MetricType.Categorical;
        IsNumeric = metric.Type is MetricType.SingleNumeric or MetricType.DualNumeric;
        RangeHint = metric.NormalRangeText == "未设置" ? string.Empty : $"正常范围：{metric.NormalRangeText}";
        IsPositive = false;
        PrimaryValueText = string.Empty;
        SecondaryValueText = string.Empty;
        Note = string.Empty;
        ValidationMessage = string.Empty;
        HasValidationError = false;

        BuildCategoryChoices(metric);

        RecordDate = DateTime.Today;
        RecordTime = DateTime.Now.TimeOfDay;
    }

    private void BuildCategoryChoices(HealthMetric metric)
    {
        Categories.Clear();
        SelectedCategoryLabel = null;

        if (metric.Type != MetricType.Categorical)
        {
            return;
        }

        foreach (var category in metric.Categories)
        {
            Categories.Add(new CategoryChoiceViewModel(category));
        }

        // 默认选中第一个档位（通常是"阴性 / -"），用户可按实际结果切换
        if (Categories.Count > 0)
        {
            SelectCategory(Categories[0]);
        }
    }

    [RelayCommand]
    private void SelectCategory(CategoryChoiceViewModel? choice)
    {
        if (choice is null)
        {
            return;
        }

        foreach (var item in Categories)
        {
            item.IsSelected = ReferenceEquals(item, choice);
        }

        SelectedCategoryLabel = choice.Label;
    }

    [RelayCommand]
    private void SetPositive() => IsPositive = true;

    [RelayCommand]
    private void SetNegative() => IsPositive = false;

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_metric is null || IsBusy)
        {
            return;
        }

        var error = Validate(out var value1, out var value2);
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
            var record = new MetricRecord
            {
                MetricId = _metric.Id,
                RecordTime = RecordDate.Date + RecordTime,
                Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
                Value1 = _metric.Type is MetricType.SingleNumeric or MetricType.DualNumeric ? value1 : null,
                Value2 = _metric.Type == MetricType.DualNumeric ? value2 : null,
                IsPositive = _metric.Type == MetricType.Boolean ? IsPositive : null,
                CategoryValue = _metric.Type == MetricType.Categorical ? SelectedCategoryLabel : null
            };

            await _metricService.SaveRecordAsync(record).ConfigureAwait(true);
            await _navigator.GoBackAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task CancelAsync() => _navigator.GoBackAsync();

    private string? Validate(out double? value1, out double? value2)
    {
        value1 = null;
        value2 = null;

        switch (_metric?.Type)
        {
            case null:
                return "指标不存在";
            case MetricType.Boolean:
                return null;
            case MetricType.Categorical:
                return string.IsNullOrWhiteSpace(SelectedCategoryLabel) ? "请选择结果档位" : null;
        }

        if (!TryParse(PrimaryValueText, out value1))
        {
            return $"「{PrimaryLabel}」请输入数字";
        }

        if (value1 is null)
        {
            return $"请填写「{PrimaryLabel}」";
        }

        if (_metric.Type != MetricType.DualNumeric)
        {
            return null;
        }

        if (!TryParse(SecondaryValueText, out value2))
        {
            return $"「{SecondaryLabel}」请输入数字";
        }

        if (value2 is null)
        {
            return $"请填写「{SecondaryLabel}」";
        }

        return null;
    }

    private static bool TryParse(string text, out double? value)
    {
        value = null;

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

        return false;
    }
}
