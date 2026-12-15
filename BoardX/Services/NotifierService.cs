using BoardX.Data;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class NotifierService(
    IDbContextFactory<AppDbContext> dbFactory,
    IEnumerable<INotifierStrategy> strategies,
    ILogger<NotifierService> logger)
{
    public async Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, string? currentUsername = null)
    {
        if (task.IsPrivate) return;

        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.SystemSettings.FirstOrDefaultAsync() ?? new SystemSetting();

        // People who lost access to the board (or never had it) hear nothing about its items.
        var people = task.AssociatedUsers.Select(u => u.Id).Concat(assignee is null ? [] : [assignee.Id]);
        var recipients = await AccessLoader.UsersWithAccessAsync(db, task.BoardId, people);

        var notificationMethods = settings.ActiveNotificationMethods ?? "";
        var strategiesToExecute = new List<INotifierStrategy>();

        if (notificationMethods.Contains("Telegram"))
        {
            var telegramStrategy = strategies.OfType<TelegramNotifierStrategy>().FirstOrDefault();
            if (telegramStrategy != null) strategiesToExecute.Add(telegramStrategy);
        }

        if (notificationMethods.Contains("Email"))
        {
            var emailStrategy = strategies.OfType<EmailNotifierStrategy>().FirstOrDefault();
            if (emailStrategy != null) strategiesToExecute.Add(emailStrategy);
        }

        foreach (var strategy in strategiesToExecute)
        {
            try
            {
                await strategy.NotifyTaskStatusChangeAsync(task, assigneeName, assignee, settings, currentUsername, recipients);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error executing notifier strategy {StrategyType}", strategy.GetType().Name);
            }
        }
    }

    public async Task NotifyReportFilerAsync(KanbanTask report, string key, User filer)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var settings = await db.SystemSettings.FirstOrDefaultAsync() ?? new SystemSetting();
        if (!(settings.ActiveNotificationMethods ?? "").Contains("Email")) return;

        var email = strategies.OfType<EmailNotifierStrategy>().FirstOrDefault();
        if (email is null) return;

        try
        {
            await email.NotifyReportFilerAsync(report, key, filer, settings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error telling the filer of report {Key}", key);
        }
    }
}
