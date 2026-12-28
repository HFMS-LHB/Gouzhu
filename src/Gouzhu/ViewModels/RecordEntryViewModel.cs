using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Models;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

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

    public bool IsSelectedNormal => IsSelected && !IsAbnormal;

    public bool IsSelectedAbnormal => IsSelected && IsAbnormal;

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsSelectedNormal));
        OnPropertyChanged(nameof(IsSelectedAbnormal));
    }
}

/// <summary>
/// 新建或编辑一条指标数据：根据指标类型动态渲染输入表单，并实时提示异常范围。
/// </summary>
public partial class RecordEntryViewModel : ObservableObject
{
    private readonly IHealthMetricService _metricService;
    private readonly IMetricEvaluationService _evaluator;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    private HealthMetric? _metric;
    private string? _editingRecordId;

    public RecordEntryViewModel(
        IHealthMetricService metricService,
        IMetricEvaluationService evaluator,
        INavigator navigator,
        IDialogService dialogService)
    {
        _metricService = metricService;
        _evaluator = evaluator;
        _navigator = navigator;
        _dialogService = dialogService;
    }

    public ObservableCollection<CategoryChoiceViewModel> Categories { get; } = new();

    [ObservableProperty]
    private string _title = "记录数据";

    [ObservableProperty]
    private string _saveButtonText = "保存记录";

    [ObservableProperty]
    private bool _isEditing;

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
    private bool _hasRangeHint;

    [ObservableProperty]
    private string _unitHint = string.Empty;

    [ObservableProperty]
    private bool _hasUnitHint;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private string _previewStatusText = string.Empty;

    [ObservableProperty]
    private bool _hasPreviewStatus;

    [ObservableProperty]
    private bool _isPreviewAbnormal;

    [ObservableProperty]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    /// <summary>阴性选中状态（与 IsPositive 互斥）。</summary>
    public bool IsNegative => !IsPositive;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnIsPositiveChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNegative));
        ClearValidation();
        UpdateLivePreview();
    }

    partial void OnPrimaryValueTextChanged(string value)
    {
        ClearValidation();
        UpdateLivePreview();
    }

    partial void OnSecondaryValueTextChanged(string value)
    {
        ClearValidation();
        UpdateLivePreview();
    }

    partial void OnSelectedCategoryLabelChanged(string? value)
    {
        ClearValidation();
        UpdateLivePreview();
    }

    public async Task InitializeAsync(string metricId, string? recordId = null)
    {
        var metric = await _metricService.GetMetricAsync(metricId).ConfigureAwait(true);
        if (metric is null)
        {
            return;
        }

        _metric = metric;
        _editingRecordId = null;
        IsEditing = false;

        MetricName = metric.Name;
        UnitText = metric.Unit;
        UnitHint = string.IsNullOrWhiteSpace(metric.Unit) ? string.Empty : $"单位：{metric.Unit}";
        HasUnitHint = !string.IsNullOrWhiteSpace(UnitHint);
        PrimaryLabel = metric.PrimaryLabel;
        SecondaryLabel = metric.SecondaryLabel;
        IsDual = metric.Type == MetricType.DualNumeric;
        IsBoolean = metric.Type == MetricType.Boolean;
        IsCategorical = metric.Type == MetricType.Categorical;
        IsNumeric = metric.Type is MetricType.SingleNumeric or MetricType.DualNumeric;
        RangeHint = metric.HasNormalRange ? metric.NormalRangeDisplayText : string.Empty;
        HasRangeHint = !string.IsNullOrWhiteSpace(RangeHint);

        IsPositive = false;
        PrimaryValueText = string.Empty;
        SecondaryValueText = string.Empty;
        Note = string.Empty;
        ClearValidation();

        BuildCategoryChoices(metric);

        if (!string.IsNullOrWhiteSpace(recordId))
        {
            var existing = await _metricService.GetRecordAsync(recordId).ConfigureAwait(true);
            if (existing is not null)
            {
                _editingRecordId = existing.Id;
                IsEditing = true;
                Title = $"编辑{metric.Name}记录";
                SaveButtonText = "保存修改";

                RecordDate = existing.RecordTime.Date;
                RecordTime = existing.RecordTime.TimeOfDay;
                Note = existing.Note ?? string.Empty;

                if (metric.Type is MetricType.SingleNumeric or MetricType.DualNumeric)
                {
                    PrimaryValueText = existing.Value1.HasValue ? _evaluator.FormatValue(existing.Value1) : string.Empty;
                    SecondaryValueText = existing.Value2.HasValue ? _evaluator.FormatValue(existing.Value2) : string.Empty;
                }
                else if (metric.Type == MetricType.Boolean)
                {
                    IsPositive = existing.IsPositive == true;
                }
                else if (metric.Type == MetricType.Categorical && !string.IsNullOrWhiteSpace(existing.CategoryValue))
                {
                    var match = Categories.FirstOrDefault(c =>
                        string.Equals(c.Label, existing.CategoryValue, StringComparison.OrdinalIgnoreCase));

                    if (match is not null)
                    {
                        SelectCategory(match);
                    }
                    else
                    {
                        // 兼容历史档位已被移除的情况：临时补回该选项便于用户查看或改选
                        var fallback = new CategoryChoiceViewModel(new MetricCategory
                        {
                            Label = existing.CategoryValue,
                            Level = Categories.Count,
                            IsAbnormal = false
                        });
                        Categories.Add(fallback);
                        SelectCategory(fallback);
                    }
                }

                UpdateLivePreview();
                return;
            }
        }

        Title = $"记录{metric.Name}";
        SaveButtonText = "保存记录";
        RecordDate = DateTime.Today;
        RecordTime = DateTime.Now.TimeOfDay;
        UpdateLivePreview();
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

        // 新建时默认选中第一个档位（通常是"阴性 / -"），用户可按实际结果切换
        if (Categories.Count > 0)
        {
            SelectCategory(Categories[0]);
        }
    }

    private void ClearValidation()
    {
        if (HasValidationError)
        {
            HasValidationError = false;
            ValidationMessage = string.Empty;
        }
    }

    /// <summary>实时评估当前输入值是否在正常范围，帮助用户在保存前及时发现误填。</summary>
    private void UpdateLivePreview()
    {
        if (_metric is null)
        {
            HasPreviewStatus = false;
            PreviewStatusText = string.Empty;
            IsPreviewAbnormal = false;
            return;
        }

        if (_metric.Type == MetricType.Boolean)
        {
            IsPreviewAbnormal = IsPositive;
            PreviewStatusText = IsPositive ? "当前为阳性（将标记异常）" : "当前为阴性（正常）";
            HasPreviewStatus = true;
            return;
        }

        if (_metric.Type == MetricType.Categorical)
        {
            if (string.IsNullOrWhiteSpace(SelectedCategoryLabel))
            {
                HasPreviewStatus = false;
                return;
            }

            var category = _metric.FindCategory(SelectedCategoryLabel);
            IsPreviewAbnormal = category?.IsAbnormal == true;
            PreviewStatusText = IsPreviewAbnormal
                ? $"「{SelectedCategoryLabel}」为异常档位"
                : $"「{SelectedCategoryLabel}」属于正常档位";
            HasPreviewStatus = true;
            return;
        }

        if (!_metric.HasNormalRange)
        {
            HasPreviewStatus = false;
            PreviewStatusText = string.Empty;
            IsPreviewAbnormal = false;
            return;
        }

        var v1Valid = TryParse(PrimaryValueText, out var v1);
        var v2Valid = TryParse(SecondaryValueText, out var v2);

        if (!v1Valid || !v2Valid || (v1 is null && v2 is null))
        {
            HasPreviewStatus = false;
            PreviewStatusText = string.Empty;
            IsPreviewAbnormal = false;
            return;
        }

        var draft = new MetricRecord
        {
            MetricId = _metric.Id,
            Value1 = v1,
            Value2 = _metric.Type == MetricType.DualNumeric ? v2 : null
        };

        var result = _evaluator.CheckAbnormal(draft, _metric);
        IsPreviewAbnormal = result.IsAbnormal;

        if (!result.IsAbnormal)
        {
            PreviewStatusText = "当前数值在正常范围内";
            HasPreviewStatus = true;
            return;
        }

        if (_metric.Type == MetricType.DualNumeric)
        {
            var parts = new List<string>();
            if (result.IsPrimaryAbnormal)
            {
                parts.Add($"{_metric.PrimaryLabel}{(result.PrimaryDirection == AbnormalDirection.High ? "偏高 ↑" : "偏低 ↓")}");
            }

            if (result.IsSecondaryAbnormal)
            {
                parts.Add($"{_metric.SecondaryLabel}{(result.SecondaryDirection == AbnormalDirection.High ? "偏高 ↑" : "偏低 ↓")}");
            }

            PreviewStatusText = string.Join(" · ", parts) + "（保存后将预警）";
        }
        else
        {
            PreviewStatusText = result.PrimaryDirection == AbnormalDirection.High
                ? "高于正常范围 ↑（保存后将预警）"
                : "低于正常范围 ↓（保存后将预警）";
        }

        HasPreviewStatus = true;
    }

    [RelayCommand]
    private void SetNow()
    {
        RecordDate = DateTime.Today;
        RecordTime = DateTime.Now.TimeOfDay;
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

        ClearValidation();
        IsBusy = true;

        try
        {
            var record = new MetricRecord
            {
                Id = _editingRecordId ?? Guid.NewGuid().ToString(),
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
    private async Task DeleteAsync()
    {
        if (!IsEditing || string.IsNullOrWhiteSpace(_editingRecordId) || IsBusy)
        {
            return;
        }

        var confirmed = await _dialogService
            .ConfirmAsync(
                "删除记录",
                $"确定删除 {(RecordDate.Date + RecordTime):yyyy-MM-dd HH:mm} 的这条记录吗？",
                "删除",
                "取消")
            .ConfigureAwait(true);

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _metricService.DeleteRecordAsync(_editingRecordId).ConfigureAwait(true);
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
            return $"「{PrimaryLabel}」请输入有效数字";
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
            return $"「{SecondaryLabel}」请输入有效数字";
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
            if (double.IsNaN(parsed) || double.IsInfinity(parsed))
            {
                return false;
            }

            value = parsed;
            return true;
        }

        return false;
    }
}
