namespace BoardX.Services;

// Opens the item side panel on whatever page is showing (the host lives in MainLayout).
// Scoped, so each signed-in circuit has its own.
public class ItemPanelService
{
    public event Func<int, Func<Task>?, Task>? OpenRequested;

    // onChanged runs after the item is saved, so the calling page can reload its own data.
    public Task OpenAsync(int taskId, Func<Task>? onChanged = null) =>
        OpenRequested?.Invoke(taskId, onChanged) ?? Task.CompletedTask;
}
