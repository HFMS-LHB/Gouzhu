namespace HealthTracker.Helpers;

public static class ColorHelper
{
    public const string DefaultAccent = "#6C4FC4";

    public static Color FromHex(string? hex, string fallbackHex = DefaultAccent)
    {
        if (!string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return Color.FromArgb(hex);
            }
            catch (Exception)
            {
                // 非法色值回退到默认主题色
            }
        }

        return Color.FromArgb(fallbackHex);
    }
}
