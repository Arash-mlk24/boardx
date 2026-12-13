using BoardX.Data;
using BoardX.Helpers;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

// Checks hourly and sends at most one reminder round per day, after DueReminders.SendHour local time.
public class DueReminderService(IServiceProvider serviceProvider, ILogger<DueReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendIfDueAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error while sending due-date reminders.");
            }
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task SendIfDueAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        var settings = await db.SystemSettings.FirstOrDefaultAsync(ct);
        if (settings is null || !settings.DueRemindersEnabled || !DueReminders.IsDue(DateTime.Now, settings.LastDueReminderOn)) return;

        var items = await db.KanbanTasks.Include(t => t.User).Include(t => t.Board)
            .Where(t => !t.IsPrivate && t.Status != Models.KanbanTaskStatus.Done && t.EstimatedDeliveryDate != null)
            .ToListAsync(ct);
        var reminders = DueReminders.Select(items, DateTime.Today);

        // Mark the day first so a failing channel can't cause repeats every hour.
        settings.LastDueReminderOn = DateTime.Today;
        await db.SaveChangesAsync(ct);
        if (reminders.Count == 0) return;

        var strategies = scope.ServiceProvider.GetServices<INotifierStrategy>();
        var methods = settings.ActiveNotificationMethods ?? "";
        foreach (var strategy in strategies)
        {
            var enabled = strategy is TelegramNotifierStrategy ? methods.Contains("Telegram")
                : strategy is EmailNotifierStrategy && methods.Contains("Email");
            if (enabled) await strategy.SendDueRemindersAsync(reminders, settings);
        }
    }
}
