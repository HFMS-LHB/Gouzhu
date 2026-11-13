using System.Text.Json;
using System.Text.RegularExpressions;

namespace HealthTracker.Models;

/// <summary>
/// 定性 / 多分类指标的一个档位（如尿蛋白的 "±"、"2+"）。
/// </summary>
public sealed class MetricCategory
{
    /// <summary>档位显示名（如 "-"、"±"、"1+"、"弱阳性"）。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>档位序号，从 0 开始，按严重程度升序（图表用它作为 Y 值）。</summary>
    public int Level { get; set; }

    /// <summary>该档位是否视为异常。</summary>
    public bool IsAbnormal { get; set; }

    public MetricCategory Clone() => new() { Label = Label, Level = Level, IsAbnormal = IsAbnormal };
}

/// <summary>
/// 指标档位的序列化 / 反序列化工具。档位以 JSON 字符串存库（列 Categories）。
/// </summary>
public static class MetricCategorySerializer
{
    /// <summary>档位文本里表示"1+、2+、3+…"的占位符，输入 N+ 会自动展开到指定上限。</summary>
    public const string PlusToken = "N+";

    /// <summary>N+ 默认展开到 4+（尿蛋白定性常见最高档位）。</summary>
    public const int DefaultMaxPlusLevel = 4;

    private static readonly Regex PlusTokenPattern = new(@"^[NnＮ]\s*[+＋]$", RegexOptions.Compiled);

    private static readonly Regex PlusTokenInTextPattern =
        new(@"(^|[,，、/|])\s*[NnＮ]\s*[+＋]\s*($|[,，、/|])", RegexOptions.Compiled);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string Serialize(IEnumerable<MetricCategory> categories) =>
        JsonSerializer.Serialize(Normalize(categories), Options);

    public static List<MetricCategory> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<MetricCategory>();
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<MetricCategory>>(json, Options);
            return parsed is null ? new List<MetricCategory>() : Normalize(parsed);
        }
        catch (JsonException)
        {
            return new List<MetricCategory>();
        }
    }

    /// <summary>
    /// 解析用户输入的档位文本（支持中英文逗号、顿号、斜杠分隔），例如 "阴性,弱阳性,阳性"。
    /// 文本中的 N+ 会自动展开成 1+、2+ … 直到 <paramref name="maxPlusLevel"/>。
    /// 档位序号按输入顺序从 0 递增。
    /// </summary>
    public static List<MetricCategory> ParseLabels(string? text, int maxPlusLevel = DefaultMaxPlusLevel)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<MetricCategory>();
        }

        var maxPlus = Math.Clamp(maxPlusLevel, 1, 10);

        var tokens = text
            .Split(new[] { ',', '，', '、', '/', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var labels = new List<string>();

        foreach (var token in tokens)
        {
            if (PlusTokenPattern.IsMatch(token))
            {
                for (var level = 1; level <= maxPlus; level++)
                {
                    labels.Add($"{level}+");
                }

                continue;
            }

            labels.Add(token);
        }

        return labels
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select((label, index) => new MetricCategory { Label = label, Level = index })
            .ToList();
    }

    /// <summary>档位文本中是否使用了 N+ 占位符。</summary>
    public static bool ContainsPlusToken(string? text) =>
        !string.IsNullOrWhiteSpace(text) && PlusTokenInTextPattern.IsMatch(text);

    private static List<MetricCategory> Normalize(IEnumerable<MetricCategory> categories) =>
        categories
            .OrderBy(c => c.Level)
            .Select((c, index) => new MetricCategory { Label = c.Label, Level = index, IsAbnormal = c.IsAbnormal })
            .ToList();
}
