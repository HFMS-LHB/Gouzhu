namespace Gouzhu.Models;

/// <summary>数值偏离正常范围的方向。</summary>
public enum AbnormalDirection
{
    /// <summary>正常。</summary>
    None = 0,

    /// <summary>低于正常范围下限。</summary>
    Low = 1,

    /// <summary>高于正常范围上限。</summary>
    High = 2
}

/// <summary>
/// 一次异常校验的结果。双数值指标中只要有一个数值超标，整体即视为异常。
/// </summary>
public sealed class AbnormalityResult
{
    public static readonly AbnormalityResult Normal = new();

    /// <summary>是否设置了第二数值（双数值指标）。</summary>
    public bool HasSecondValue { get; init; }

    /// <summary>第一数值（或单数值）的偏离方向。</summary>
    public AbnormalDirection PrimaryDirection { get; init; }

    /// <summary>第二数值的偏离方向。</summary>
    public AbnormalDirection SecondaryDirection { get; init; }

    /// <summary>阴阳性指标是否为阳性（阳性视为异常）。</summary>
    public bool BooleanAbnormal { get; init; }

    /// <summary>定性 / 多分类指标选中的档位是否标记为异常。</summary>
    public bool CategoryAbnormal { get; init; }

    /// <summary>是否异常（任一数值超标 / 阳性 / 异常档位 即为异常）。</summary>
    public bool IsAbnormal =>
        PrimaryDirection != AbnormalDirection.None
        || SecondaryDirection != AbnormalDirection.None
        || BooleanAbnormal
        || CategoryAbnormal;

    /// <summary>第一数值是否异常。</summary>
    public bool IsPrimaryAbnormal => PrimaryDirection != AbnormalDirection.None;

    /// <summary>第二数值是否异常。</summary>
    public bool IsSecondaryAbnormal => SecondaryDirection != AbnormalDirection.None;

    /// <summary>主值（或阴阳性/定性）独立的箭头字符，避免双数值互相干扰。</summary>
    public string PrimaryArrowGlyph =>
        PrimaryDirection switch
        {
            AbnormalDirection.High => "↑",
            AbnormalDirection.Low => "↓",
            _ => BooleanAbnormal || CategoryAbnormal ? "↑" : string.Empty
        };

    /// <summary>第二数值独立的箭头字符。</summary>
    public string SecondaryArrowGlyph =>
        SecondaryDirection switch
        {
            AbnormalDirection.High => "↑",
            AbnormalDirection.Low => "↓",
            _ => string.Empty
        };

    /// <summary>
    /// 用于汇总预警箭头的方向：优先取"偏高"，其次"偏低"，正常时为 None。
    /// </summary>
    public AbnormalDirection ArrowDirection =>
        PrimaryDirection == AbnormalDirection.High || SecondaryDirection == AbnormalDirection.High
            ? AbnormalDirection.High
            : PrimaryDirection == AbnormalDirection.Low || SecondaryDirection == AbnormalDirection.Low
                ? AbnormalDirection.Low
                : BooleanAbnormal
                    ? AbnormalDirection.High
                    : CategoryAbnormal
                        ? AbnormalDirection.High
                        : AbnormalDirection.None;

    /// <summary>综合箭头字符（↑ / ↓）。</summary>
    public string ArrowGlyph => ArrowDirection switch
    {
        AbnormalDirection.High => "↑",
        AbnormalDirection.Low => "↓",
        _ => string.Empty
    };

    /// <summary>可读的异常状态标签（避免仅靠颜色传达状态）。</summary>
    public string StatusLabel
    {
        get
        {
            if (!IsAbnormal)
            {
                return "正常";
            }

            if (BooleanAbnormal)
            {
                return "阳性异常";
            }

            if (CategoryAbnormal)
            {
                return "异常档位";
            }

            if (HasSecondValue)
            {
                if (IsPrimaryAbnormal && IsSecondaryAbnormal)
                {
                    return "两项均异常";
                }

                var dir = IsPrimaryAbnormal ? PrimaryDirection : SecondaryDirection;
                return dir == AbnormalDirection.High ? "偏高 ↑" : "偏低 ↓";
            }

            return PrimaryDirection == AbnormalDirection.High ? "偏高 ↑" : "偏低 ↓";
        }
    }
}
