using System.Net.Http.Headers;
using BoardX.Models;

namespace BoardX.Services;

public class TelegramBackupStrategy(HttpClient httpClient, EncryptionService encryptionService, ILogger<TelegramBackupStrategy> logger) : IBackupStrategy
{
    public async Task SendBackupAsync(string dbFilePath, CancellationToken cancellationToken, SystemSetting settings)
    {
        var token = encryptionService.Decrypt(settings.TelegramBotToken);
        var channelId = settings.TelegramChannelId;

        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(channelId))
        {
            logger.LogWarning("Telegram BotToken or ChannelId is not configured. Skipping backup upload.");
            return;
        }

        try
        {
            logger.LogInformation("Sending database backup to Telegram channel...");
            var url = $"https://api.telegram.org/bot{token}/sendDocument";

            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(channelId), "chat_id");
            form.Add(new StringContent($"Database backup {DateTime.Now:yyyy-MM-dd}"), "caption");
            var topicId = settings.TelegramTopicId;
            if (!string.IsNullOrEmpty(topicId) && int.TryParse(topicId, out int threadId))
            {
                form.Add(new StringContent(threadId.ToString()), "message_thread_id");
            }

            await using var fileStream = File.OpenRead(dbFilePath);
            var fileContent = new StreamContent(fileStream);
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
            form.Add(fileContent, "document", Path.GetFileName(dbFilePath));

            var response = await httpClient.PostAsync(url, form, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var responseStr = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogError("Failed to send DB backup to Telegram. Status Code: {StatusCode}, Error: {Error}", response.StatusCode, responseStr);
            }
            else
            {
                logger.LogInformation("Database backup sent successfully to Telegram.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while sending backup to Telegram.");
        }
    }
}
