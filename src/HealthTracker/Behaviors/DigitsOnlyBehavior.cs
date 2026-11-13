using System.Text;

namespace HealthTracker.Behaviors;

/// <summary>
/// 只允许输入数字（用于"最大保留条数"这类纯数字输入框）。
/// Windows 端即使把键盘设为 Numeric 仍能敲字母，这里统一过滤掉。
/// </summary>
public class DigitsOnlyBehavior : Behavior<Entry>
{
    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        bindable.TextChanged += OnTextChanged;
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        base.OnDetachingFrom(bindable);
    }

    private static void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not Entry entry)
        {
            return;
        }

        var current = e.NewTextValue ?? string.Empty;
        var builder = new StringBuilder(current.Length);

        foreach (var ch in current)
        {
            if (char.IsDigit(ch))
            {
                builder.Append(ch);
            }
        }

        var filtered = builder.ToString();

        if (filtered == current)
        {
            return;
        }

        var cursor = entry.CursorPosition;
        entry.Text = filtered;
        entry.CursorPosition = Math.Min(cursor, filtered.Length);
    }
}
