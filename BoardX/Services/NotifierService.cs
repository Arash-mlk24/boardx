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
                await strategy.NotifyTaskStatusChangeAsync(task, assigneeName, assignee, settings, currentUsername);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error executing notifier strategy {StrategyType}", strategy.GetType().Name);
            }
        }
    }
}
