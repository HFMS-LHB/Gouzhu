using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gouzhu.Helpers;
using Gouzhu.Models;
using Gouzhu.Services;

namespace Gouzhu.ViewModels;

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

/// <summary>编辑页里的一个档位（可切换是否视为异常）。</summary>
public partial class CategoryEditorViewModel : ObservableObject
{
    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private bool _isAbnormal;
}

/// <summary>编辑页里的一个分类选项。</summary>
public partial class GroupOptionViewModel : ObservableObject
{
    public GroupOptionViewModel(MetricGroup group)
    {
        Id = group.Id;
        Name = group.Name;
    }

    public string Id { get; }

    public string Name { get; }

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
        "#6C4FC4", "#3D7EFF", "#0F9D86", "#16A34A", "#D97706", "#DC2626", "#DB2777", "#64748B"
    };

    private readonly IHealthMetricService _metricService;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogService;

    private HealthMetric? _existing;
    private MetricType _originalType = MetricType.SingleNumeric;
    private bool _suppressCategoryRebuild;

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

    public ObservableCollection<CategoryEditorViewModel> CategoryEditors { get; } = new();

    public ObservableCollection<GroupOptionViewModel> Groups { get; } = new();

    [ObservableProperty]
    private string? _selectedGroupId;

    [ObservableProperty]
    private string _newGroupName = string.Empty;

    [ObservableProperty]
    private bool _isFollowed = true;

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
    private bool _isCategoricalType;

    [ObservableProperty]
    private string _categoriesText = "阴性,弱阳性,阳性";

    [ObservableProperty]
    private bool _isNPlusUsed;

    [ObservableProperty]
    private string _maxPlusLevelText = MetricCategorySerializer.DefaultMaxPlusLevel.ToString();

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

    public bool IsNotBusy => !IsBusy;

    /// <summary>编辑已有指标且切换了指标类型时提醒用户历史记录格式差异。</summary>
    public bool ShowTypeChangeWarning => IsEditing && MetricType != _originalType;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(ShowTypeChangeWarning));

    public async Task InitializeAsync(string? metricId, string? defaultGroupId = null)
    {
        await LoadGroupsAsync(defaultGroupId).ConfigureAwait(true);

        if (string.IsNullOrWhiteSpace(metricId))
        {
            _existing = null;
            _originalType = MetricType.SingleNumeric;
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
        _originalType = metric.Type;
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
        SelectGroupById(metric.GroupId);
        IsFollowed = metric.IsFollowed;

        if (metric.Type == MetricType.Categorical && metric.Categories.Count > 0)
        {
            _suppressCategoryRebuild = true;
            CategoriesText = string.Join(",", metric.Categories.Select(c => c.Label));
            IsNPlusUsed = MetricCategorySerializer.ContainsPlusToken(CategoriesText);
            _suppressCategoryRebuild = false;
            RebuildCategoryEditors(metric.Categories);
        }

        OnPropertyChanged(nameof(ShowTypeChangeWarning));
    }

    private async Task LoadGroupsAsync(string? defaultGroupId)
    {
        var groups = await _metricService.GetGroupsAsync().ConfigureAwait(true);

        Groups.Clear();
        foreach (var group in groups)
        {
            Groups.Add(new GroupOptionViewModel(group));
        }

        if (!string.IsNullOrWhiteSpace(defaultGroupId) && Groups.Any(g => g.Id == defaultGroupId))
        {
            SelectGroupById(defaultGroupId);
            return;
        }

        if (string.IsNullOrEmpty(SelectedGroupId))
        {
            // 新建指标默认归入"其他"
            var fallback = Groups.FirstOrDefault(g => g.Name == "其他") ?? Groups.FirstOrDefault();
            SelectGroupById(fallback?.Id);
        }
        else
        {
            SelectGroupById(SelectedGroupId);
        }
    }

    private void SelectGroupById(string? id)
    {
        SelectedGroupId = null;

        foreach (var group in Groups)
        {
            group.IsSelected = id is not null && group.Id == id;

            if (group.IsSelected)
            {
                SelectedGroupId = group.Id;
            }
        }
    }

    [RelayCommand]
    private void SelectGroup(GroupOptionViewModel? option)
    {
        if (option is null)
        {
            return;
        }

        foreach (var group in Groups)
        {
            group.IsSelected = ReferenceEquals(group, option);
        }

        SelectedGroupId = option.Id;
    }

    [RelayCommand]
    private async Task CreateGroupAsync()
    {
        var name = NewGroupName.Trim();

        if (name.Length == 0)
        {
            ValidationMessage = "请输入分类名称";
            HasValidationError = true;
            return;
        }

        HasValidationError = false;
        ValidationMessage = string.Empty;

        var group = await _metricService.AddGroupAsync(name).ConfigureAwait(true);

        if (Groups.All(g => g.Id != group.Id))
        {
            Groups.Add(new GroupOptionViewModel(group));
        }

        NewGroupName = string.Empty;
        SelectGroupById(group.Id);
    }

    private static string Format(double? value) => value.HasValue ? value.Value.ToString("0.##") : string.Empty;

    partial void OnMetricTypeChanged(MetricType value)
    {
        IsNumericType = value is MetricType.SingleNumeric or MetricType.DualNumeric;
        IsSingleType = value == MetricType.SingleNumeric;
        IsDualType = value == MetricType.DualNumeric;
        IsBooleanType = value == MetricType.Boolean;
        IsCategoricalType = value == MetricType.Categorical;
        OnPropertyChanged(nameof(ShowTypeChangeWarning));

        if (value == MetricType.Categorical && CategoryEditors.Count == 0)
        {
            RebuildCategoryEditors(markRestAbnormal: true);
        }
    }

    partial void OnCategoriesTextChanged(string value)
    {
        IsNPlusUsed = MetricCategorySerializer.ContainsPlusToken(value);

        if (!_suppressCategoryRebuild)
        {
            RebuildCategoryEditors();
        }
    }

    partial void OnMaxPlusLevelTextChanged(string value)
    {
        if (IsCategoricalType && !_suppressCategoryRebuild)
        {
            RebuildCategoryEditors();
        }
    }

    /// <summary>N+ 展开上限（1~10，非法时回退到默认 4）。</summary>
    private int GetMaxPlusLevel() =>
        int.TryParse(MaxPlusLevelText.Trim(), out var value) && value is >= 1 and <= 10
            ? value
            : MetricCategorySerializer.DefaultMaxPlusLevel;

    /// <summary>
    /// 根据档位文本重建编辑项，优先保留用户已经设置的异常标记；
    /// 套用模板时默认把第 1 档作为正常、其余档位标记为异常。
    /// </summary>
    private void RebuildCategoryEditors(IReadOnlyList<MetricCategory>? source = null, bool markRestAbnormal = false)
    {
        var previousFlags = CategoryEditors.ToDictionary(
            e => e.Label,
            e => e.IsAbnormal,
            StringComparer.OrdinalIgnoreCase);

        var parsed = MetricCategorySerializer.ParseLabels(CategoriesText, GetMaxPlusLevel());

        CategoryEditors.Clear();

        for (var i = 0; i < parsed.Count; i++)
        {
            var category = parsed[i];
            bool abnormal;

            if (source is not null)
            {
                abnormal = source.FirstOrDefault(s =>
                    string.Equals(s.Label, category.Label, StringComparison.OrdinalIgnoreCase))?.IsAbnormal
                    ?? category.IsAbnormal;
            }
            else if (markRestAbnormal)
            {
                abnormal = i > 0;
            }
            else if (previousFlags.TryGetValue(category.Label, out var preserved))
            {
                abnormal = preserved;
            }
            else
            {
                // 新展开的加号档位（如 5+）默认标记为异常，更符合检验单直觉
                abnormal = category.Label.EndsWith("+", StringComparison.Ordinal);
            }

            CategoryEditors.Add(new CategoryEditorViewModel
            {
                Label = category.Label,
                IsAbnormal = abnormal
            });
        }
    }

    /// <summary>常用档位模板（套用后自动将首个档位设为正常、其余档位设为异常）。</summary>
    [RelayCommand]
    private void ApplyCategoryTemplate(string? template)
    {
        var next = template switch
        {
            "urine" => "-,±,N+",
            "three" => "阴性,弱阳性,阳性",
            "two" => "阴性,阳性",
            _ => CategoriesText
        };

        _suppressCategoryRebuild = true;
        CategoriesText = next;
        IsNPlusUsed = MetricCategorySerializer.ContainsPlusToken(next);
        _suppressCategoryRebuild = false;

        RebuildCategoryEditors(markRestAbnormal: true);
    }

    [RelayCommand]
    private void ToggleCategoryAbnormal(CategoryEditorViewModel? item)
    {
        if (item is not null)
        {
            item.IsAbnormal = !item.IsAbnormal;
        }
    }

    [RelayCommand]
    private void SelectType(string? type)
    {
        MetricType = type switch
        {
            nameof(MetricType.DualNumeric) => MetricType.DualNumeric,
            nameof(MetricType.Boolean) => MetricType.Boolean,
            nameof(MetricType.Categorical) => MetricType.Categorical,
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

            metric.CategoryOptions = IsCategoricalType
                ? MetricCategorySerializer.Serialize(CategoryEditors.Select(e => new MetricCategory
                {
                    Label = e.Label,
                    IsAbnormal = e.IsAbnormal
                }))
                : null;

            metric.GroupId = SelectedGroupId;
            metric.IsFollowed = IsFollowed;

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
        if (_existing is null || IsBusy)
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

        IsBusy = true;
        try
        {
            await _metricService.DeleteMetricAsync(_existing.Id).ConfigureAwait(true);
            await _navigator.GoBackAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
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

        if (IsCategoricalType)
        {
            if (IsNPlusUsed
                && !(int.TryParse(MaxPlusLevelText.Trim(), out var maxPlus) && maxPlus is >= 1 and <= 10))
            {
                return "N+ 展开上限需为 1~10 的整数";
            }

            if (CategoryEditors.Count == 0)
            {
                return "请至少填写一个档位，例如：阴性,弱阳性,阳性";
            }

            if (CategoryEditors.Count == 1)
            {
                return "定性指标至少需要两个档位";
            }

            if (CategoryEditors.Any(e => string.IsNullOrWhiteSpace(e.Label)))
            {
                return "档位名称不能为空";
            }

            return null;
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
            if (double.IsNaN(parsed) || double.IsInfinity(parsed))
            {
                error = "请输入有效数字";
                return false;
            }

            value = parsed;
            return true;
        }

        error = "请输入数字";
        return false;
    }
}
