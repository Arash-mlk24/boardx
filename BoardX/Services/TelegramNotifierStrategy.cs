using BoardX.Models;
using System.Text;
using System.Text.Json;

namespace BoardX.Services;

public class TelegramNotifierStrategy(HttpClient httpClient, EncryptionService encryptionService, ILogger<TelegramNotifierStrategy> logger) : INotifierStrategy
{
    public async Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, SystemSetting settings, string? currentUsername)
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
                notifiedNames.AddRange(task.AssociatedUsers.Select(u => u.Name));
            }
            else
            {
                if (assignee != null) notifiedNames.Add(assignee.Name);
                notifiedNames.AddRange(task.AssociatedUsers.Where(u => u.Username != currentUsername).Select(u => u.Name));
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
}
