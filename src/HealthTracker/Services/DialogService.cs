namespace HealthTracker.Services;

/// <summary>
/// 对 View 层的弹窗能力做抽象，避免 ViewModel 直接依赖 Page。
/// </summary>
public interface IDialogService
{
    Task AlertAsync(string title, string message, string cancel = "确定");

    Task<bool> ConfirmAsync(string title, string message, string accept = "确定", string cancel = "取消");

    /// <summary>弹出输入框，取消时返回 null。</summary>
    Task<string?> PromptAsync(
        string title,
        string message,
        string initialValue = "",
        string accept = "确定",
        string cancel = "取消");
}

public class DialogService : IDialogService
{
    private static Page? CurrentPage =>
        Shell.Current?.CurrentPage
        ?? Application.Current?.Windows.FirstOrDefault()?.Page;

    public async Task AlertAsync(string title, string message, string cancel = "确定")
    {
        if (CurrentPage is { } page)
        {
            await page.DisplayAlertAsync(title, message, cancel);
        }
    }

    public async Task<bool> ConfirmAsync(string title, string message, string accept = "确定", string cancel = "取消")
    {
        if (CurrentPage is { } page)
        {
            return await page.DisplayAlertAsync(title, message, accept, cancel);
        }

        return false;
    }

    public async Task<string?> PromptAsync(
        string title,
        string message,
        string initialValue = "",
        string accept = "确定",
        string cancel = "取消")
    {
        if (CurrentPage is not { } page)
        {
            return null;
        }

        return await page.DisplayPromptAsync(title, message, accept, cancel, initialValue: initialValue);
    }
}
