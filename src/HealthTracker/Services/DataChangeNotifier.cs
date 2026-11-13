namespace HealthTracker.Services;

/// <summary>数据变更通知：任何写库操作后触发，用于"数据变动时自动备份"。</summary>
public interface IDataChangeNotifier
{
    event EventHandler? Changed;

    void NotifyChanged();
}

public sealed class DataChangeNotifier : IDataChangeNotifier
{
    public event EventHandler? Changed;

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
