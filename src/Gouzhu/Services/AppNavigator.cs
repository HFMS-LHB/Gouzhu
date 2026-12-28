using Gouzhu.ViewModels;
using Gouzhu.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Gouzhu.Services;

/// <summary>
/// 页面导航抽象：ViewModel 通过它跳转页面，页面实例由 DI 容器创建。
/// </summary>
public interface INavigator
{
    Task GoToMetricDetailAsync(string metricId);

    Task GoToMetricEditorAsync(string? metricId = null, string? defaultGroupId = null);

    Task GoToRecordEntryAsync(string metricId, string? recordId = null);

    Task GoToMetricsAsync();

    Task GoToGroupMetricsAsync(string? groupId, string groupName);

    Task GoToGroupManageAsync();

    Task GoToBackupAsync();

    Task GoToSettingsAsync();

    /// <summary>切换到指定主导航页（0=健康总览，1=指标管理，2=备份与恢复，3=设置）。</summary>
    Task GoToTabAsync(int tabIndex);

    Task GoBackAsync();
}

public class AppNavigator : INavigator
{
    private readonly IServiceProvider _services;

    public AppNavigator(IServiceProvider services)
    {
        _services = services;
    }

    private static INavigation? Navigation =>
        Shell.Current?.Navigation
        ?? Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;

    public async Task GoToMetricDetailAsync(string metricId)
    {
        var page = _services.GetRequiredService<MetricDetailPage>();
        if (page.BindingContext is MetricDetailViewModel viewModel)
        {
            await viewModel.InitializeAsync(metricId).ConfigureAwait(true);
        }

        await PushAsync(page).ConfigureAwait(true);
    }

    public async Task GoToMetricEditorAsync(string? metricId = null, string? defaultGroupId = null)
    {
        var page = _services.GetRequiredService<MetricEditPage>();
        if (page.BindingContext is MetricEditViewModel viewModel)
        {
            await viewModel.InitializeAsync(metricId, defaultGroupId).ConfigureAwait(true);
        }

        await PushAsync(page).ConfigureAwait(true);
    }

    public async Task GoToRecordEntryAsync(string metricId, string? recordId = null)
    {
        var page = _services.GetRequiredService<RecordEntryPage>();
        if (page.BindingContext is RecordEntryViewModel viewModel)
        {
            await viewModel.InitializeAsync(metricId, recordId).ConfigureAwait(true);
        }

        await PushAsync(page).ConfigureAwait(true);
    }

    public async Task GoToMetricsAsync()
    {
        if (Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("//metrics").ConfigureAwait(true);
        }
    }

    public async Task GoToGroupMetricsAsync(string? groupId, string groupName)
    {
        var page = _services.GetRequiredService<MetricsGroupPage>();
        if (page.BindingContext is GroupMetricsViewModel viewModel)
        {
            await viewModel.InitializeAsync(groupId, groupName).ConfigureAwait(true);
        }

        await PushAsync(page).ConfigureAwait(true);
    }

    public async Task GoToGroupManageAsync()
    {
        var page = _services.GetRequiredService<GroupManagePage>();
        await PushAsync(page).ConfigureAwait(true);
    }

    public async Task GoToBackupAsync()
    {
        if (Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("//backup").ConfigureAwait(true);
        }
    }

    public async Task GoToSettingsAsync()
    {
        if (Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("//settings").ConfigureAwait(true);
        }
    }

    public async Task GoToTabAsync(int tabIndex)
    {
        if (Shell.Current is null)
        {
            return;
        }

        var routes = new[] { "//dashboard", "//metrics", "//backup", "//settings" };

        if (tabIndex < 0 || tabIndex >= routes.Length)
        {
            return;
        }

        await Shell.Current.GoToAsync(routes[tabIndex]).ConfigureAwait(true);
    }

    public async Task GoBackAsync()
    {
        if (Navigation is { } navigation && navigation.NavigationStack.Count > 1)
        {
            await navigation.PopAsync().ConfigureAwait(true);
        }
    }

    private static async Task PushAsync(Page page)
    {
        if (Navigation is { } navigation)
        {
            await navigation.PushAsync(page).ConfigureAwait(true);
        }
    }
}
