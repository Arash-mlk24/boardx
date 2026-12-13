namespace BoardX.Models;

public class SystemSetting
{
    public int Id { get; set; }
    public string ActiveNotificationMethods { get; set; } = "Telegram";
    
    public string DefaultAssociatedUserIds { get; set; } = string.Empty;

    // Morning reminders for items due tomorrow or overdue, sent through the active notification methods.
    public bool DueRemindersEnabled { get; set; }
    public DateTime? LastDueReminderOn { get; set; }

    // Telegram specific settings
    public bool TelegramNotifyGroup { get; set; } = true;
    public bool TelegramNotifyAssignee { get; set; } = false;
    
    public string TelegramBotToken { get; set; } = string.Empty;
    public string TelegramGroupId { get; set; } = string.Empty;
    public string TelegramTopicId { get; set; } = string.Empty;
    public string TelegramChannelId { get; set; } = string.Empty;
    public string TelegramProxyUrl { get; set; } = string.Empty;

    // Email specific settings
    public string EmailServer { get; set; } = string.Empty;
    public int EmailPort { get; set; } = 587;
    public string EmailSenderEmail { get; set; } = string.Empty;
    public string EmailSenderPassword { get; set; } = string.Empty;
    public bool EmailUseSSL { get; set; } = false;
    public string EmailReceiverEmails { get; set; } = string.Empty;
}
