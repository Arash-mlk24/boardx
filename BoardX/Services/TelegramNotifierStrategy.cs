using BoardX.Helpers;
using BoardX.Models;
using System.Text;
using System.Text.Json;

namespace BoardX.Services;

public class TelegramNotifierStrategy(HttpClient httpClient, EncryptionService encryptionService, ILogger<TelegramNotifierStrategy> logger) : INotifierStrategy
{
    public async Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, SystemSetting settings, string? currentUsername, IReadOnlySet<int> recipientIds)
    {
        var token = encryptionService.Decrypt(settings.TelegramBotToken);
        var groupId = settings.TelegramGroupId;
        var topicId = settings.TelegramTopicId;

        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(groupId))
        {
            logger.LogWarning("Telegram BotToken or GroupId is not configured.");
            return;
        }

        List<string> notifiedNames = new();
        bool isAssigneeTheChanger = currentUsername != null && assignee != null && string.Equals(assignee.Username, currentUsername, StringComparison.OrdinalIgnoreCase);

        if (settings.TelegramNotifyAssignee)
        {
            if (isAssigneeTheChanger)
            {
                notifiedNames.AddRange(task.AssociatedUsers.Where(u => !u.IsDeleted && recipientIds.Contains(u.Id)).Select(u => u.Name));
            }
            else
            {
                if (assignee != null && recipientIds.Contains(assignee.Id)) notifiedNames.Add(assignee.Name);
                notifiedNames.AddRange(task.AssociatedUsers.Where(u => !u.IsDeleted && recipientIds.Contains(u.Id) && u.Username != currentUsername).Select(u => u.Name));
            }
        }

        string message = $"Task \"{task.Title}\" status updated to *{task.Status}*.\nAssignee: {assigneeName}";
        if (notifiedNames.Count > 0)
        {
            message += $"\nNotified: {string.Join(", ", notifiedNames.Distinct())}";
        }

        var url = $"https://api.telegram.org/bot{token}/sendMessage";
        var payload = new Dictionary<string, object>
        {
            { "chat_id", groupId },
            { "text", message },
            { "parse_mode", "Markdown" }
        };

        if (!string.IsNullOrEmpty(topicId) && int.TryParse(topicId, out int threadId))
        {
            payload.Add("message_thread_id", threadId);
        }

        try
        {
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(url, content);
            
            if (!response.IsSuccessStatusCode)
            {
                var responseStr = await response.Content.ReadAsStringAsync();
                logger.LogError("Failed to send Telegram notification. Status Code: {StatusCode}, Error: {Error}", response.StatusCode, responseStr);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending Telegram notification for task {TaskId}", task.Id);
        }
    }

    public async Task SendDueRemindersAsync(IReadOnlyList<DueReminder> reminders, SystemSetting settings)
    {
        var token = encryptionService.Decrypt(settings.TelegramBotToken);
        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(settings.TelegramGroupId) || reminders.Count == 0) return;

        var today = DateTime.Today;
        var text = new StringBuilder("Due soon or overdue:\n");
        foreach (var reminder in reminders)
        {
            text.Append('\n').Append(reminder.Assignee.Name).Append('\n');
            foreach (var item in reminder.Items) text.Append("• ").Append(DueReminders.Line(item, today)).Append('\n');
        }

        var payload = new Dictionary<string, object> { { "chat_id", settings.TelegramGroupId }, { "text", text.ToString() } };
        if (int.TryParse(settings.TelegramTopicId, out var threadId)) payload.Add("message_thread_id", threadId);

        try
        {
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync($"https://api.telegram.org/bot{token}/sendMessage", content);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Failed to send Telegram due reminders. Status Code: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending Telegram due reminders");
        }
    }
}
