using SkiaSharp;

namespace HealthTracker.Helpers;

/// <summary>
/// 图表字体辅助：SkiaSharp 默认字体不含中文字形，这里按平台查找一个支持中文的字体族，
/// 供 LiveCharts 的提示框（Tooltip）等 Skia 绘制的文本使用。
/// </summary>
public static class ChartFonts
{
    /// <summary>支持中文的字体族名；找不到时为 null（回退到 Skia 默认字体）。</summary>
    public static string? CjkFamilyName { get; } = ResolveCjkFamilyName();

    private static string? ResolveCjkFamilyName()
    {
        foreach (var character in new[] { '中', '尿', '阴' })
        {
            try
            {
                using var typeface = SKFontManager.Default.MatchCharacter(character);
                if (typeface is not null && !string.IsNullOrWhiteSpace(typeface.FamilyName))
                {
                    return typeface.FamilyName;
                }
            }
            catch (Exception)
            {
                // 平台字体服务不可用时回退
            }
        }

        return null;
    }
}
