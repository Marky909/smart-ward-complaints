namespace SmartWard.Services;

public record DatabaseStatus(bool IsConfigured);

public class AppStateNotifier
{
    public event Action? OnUnreadChanged;
    public void NotifyUnreadChanged() => OnUnreadChanged?.Invoke();
}
