using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Services;

public interface INotifierStrategy
{
    Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, SystemSetting settings, string? currentUsername, IReadOnlySet<int> recipientIds);
    Task SendDueRemindersAsync(IReadOnlyList<DueReminder> reminders, SystemSetting settings);
}

public interface IBackupStrategy
{
    Task SendBackupAsync(string dbFilePath, CancellationToken cancellationToken, SystemSetting settings);
}
