using BoardX.Models;

namespace BoardX.Services;

public interface INotifierStrategy
{
    Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, SystemSetting settings, string? currentUsername);
}

public interface IBackupStrategy
{
    Task SendBackupAsync(string dbFilePath, CancellationToken cancellationToken, SystemSetting settings);
}
