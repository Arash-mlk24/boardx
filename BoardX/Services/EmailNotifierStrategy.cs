using BoardX.Helpers;
using BoardX.Models;
using MailKit;
using MailKit.Net.Smtp;
using MimeKit;
using MailKit.Security;

namespace BoardX.Services;

public class EmailNotifierStrategy(EncryptionService encryptionService, BoardX.Configuration.BoardXOptions boardX, ILogger<EmailNotifierStrategy> logger) : INotifierStrategy
{
    public async Task NotifyTaskStatusChangeAsync(KanbanTask task, string assigneeName, User? assignee, SystemSetting settings, string? currentUsername, IReadOnlySet<int> recipientIds)
    {
        var server = settings.EmailServer;
        var portStr = settings.EmailPort;
        var senderEmail = settings.EmailSenderEmail;
        var senderPassword = encryptionService.Decrypt(settings.EmailSenderPassword) ?? string.Empty;
        var useSsl = settings.EmailUseSSL;
        
        var receiversConfig = settings.EmailReceiverEmails?.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()) ?? [];
        
        var receiverEmails = new List<string>(receiversConfig);
        
        bool isAssigneeTheChanger = currentUsername != null && assignee != null && string.Equals(assignee.Username, currentUsername, StringComparison.OrdinalIgnoreCase);

        if (isAssigneeTheChanger)
        {
            foreach (var associate in task.AssociatedUsers.Where(a => !a.IsDeleted && recipientIds.Contains(a.Id)))
            {
                if (!string.IsNullOrWhiteSpace(associate.Email) && !receiverEmails.Contains(associate.Email))
                {
                    receiverEmails.Add(associate.Email);
                }
            }
        }
        else
        {
            if (assignee != null && recipientIds.Contains(assignee.Id) && !string.IsNullOrWhiteSpace(assignee.Email) && !receiverEmails.Contains(assignee.Email))
            {
                receiverEmails.Add(assignee.Email);
            }
            
            foreach (var associate in task.AssociatedUsers.Where(a => !a.IsDeleted && recipientIds.Contains(a.Id)))
            {
                if (associate.Username != currentUsername && !string.IsNullOrWhiteSpace(associate.Email) && !receiverEmails.Contains(associate.Email))
                {
                    receiverEmails.Add(associate.Email);
                }
            }
        }

        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(senderEmail) || receiverEmails.Count == 0)
        {
            logger.LogWarning("Email configuration is incomplete or no receivers specified. Skipping email notification.");
            return;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(boardX.OrganizationName, senderEmail));
            
            foreach (var email in receiverEmails)
            {
                message.To.Add(new MailboxAddress("", email));
            }

            message.Subject = $"Task Status Updated: {task.Title}";
            
            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = $@"
                    <h2>Task Status Updated</h2>
                    <p><strong>Task:</strong> {task.Title}</p>
                    <p><strong>New Status:</strong> {task.Status}</p>
                    <p><strong>Assignee:</strong> {assigneeName}</p>
                ",
                TextBody = $"Task '{task.Title}' status updated to {task.Status}.\nAssignee: {assigneeName}"
            };

            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            var options = useSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            
            await client.ConnectAsync(server, portStr, options);
            await client.AuthenticateAsync(senderEmail, senderPassword);
            await client.SendAsync(new SendRequest(message));
            await client.DisconnectAsync(true);
            
            logger.LogInformation("Email notification sent for task {TaskId}", task.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending Email notification for task {TaskId}", task.Id);
        }
    }

    public async Task NotifyReportFilerAsync(KanbanTask report, string key, User filer, SystemSetting settings)
    {
        if (string.IsNullOrWhiteSpace(filer.Email) || string.IsNullOrEmpty(settings.EmailServer) || string.IsNullOrEmpty(settings.EmailSenderEmail)) return;

        var password = encryptionService.Decrypt(settings.EmailSenderPassword) ?? string.Empty;
        var outcome = report.Status == KanbanTaskStatus.Done ? "is done" : "is ready for review";
        var title = System.Net.WebUtility.HtmlEncode(report.Title);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(boardX.OrganizationName, settings.EmailSenderEmail));
        message.To.Add(new MailboxAddress(filer.Name, filer.Email));
        message.Subject = $"Your support report {key} {outcome}";
        message.Body = new BodyBuilder
        {
            HtmlBody = $"<h2>Support report update</h2><p>The report you filed, <strong>{key}: {title}</strong>, {outcome}.</p>",
            TextBody = $"The report you filed, {key}: {report.Title}, {outcome}."
        }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(settings.EmailServer, settings.EmailPort, settings.EmailUseSSL ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
        await client.AuthenticateAsync(settings.EmailSenderEmail, password);
        await client.SendAsync(new SendRequest(message));
        await client.DisconnectAsync(true);
        logger.LogInformation("Filer of report {Key} notified", key);
    }

    public async Task SendDueRemindersAsync(IReadOnlyList<DueReminder> reminders, SystemSetting settings)
    {
        if (string.IsNullOrEmpty(settings.EmailServer) || string.IsNullOrEmpty(settings.EmailSenderEmail)) return;
        var password = encryptionService.Decrypt(settings.EmailSenderPassword) ?? string.Empty;
        var today = DateTime.Today;

        // Each person gets only their own list.
        var withEmail = reminders.Where(r => !string.IsNullOrWhiteSpace(r.Assignee.Email)).ToList();
        if (withEmail.Count == 0) return;

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(settings.EmailServer, settings.EmailPort, settings.EmailUseSSL ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(settings.EmailSenderEmail, password);
            foreach (var reminder in withEmail)
            {
                var lines = reminder.Items.Select(i => DueReminders.Line(i, today)).ToList();
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(boardX.OrganizationName, settings.EmailSenderEmail));
                message.To.Add(new MailboxAddress(reminder.Assignee.Name, reminder.Assignee.Email));
                message.Subject = $"{lines.Count} item(s) due soon or overdue";
                message.Body = new BodyBuilder
                {
                    TextBody = string.Join("\n", lines),
                    HtmlBody = "<ul>" + string.Concat(lines.Select(l => $"<li>{System.Net.WebUtility.HtmlEncode(l)}</li>")) + "</ul>"
                }.ToMessageBody();
                await client.SendAsync(new SendRequest(message));
            }
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending due reminder emails");
        }
    }
}
