using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using BoardX.Models;

namespace BoardX.Services;

public class EmailBackupStrategy(EncryptionService encryptionService, BoardX.Configuration.BoardXOptions boardX, ILogger<EmailBackupStrategy> logger) : IBackupStrategy
{
    public async Task SendBackupAsync(string dbFilePath, CancellationToken cancellationToken, SystemSetting settings)
    {
        var server = settings.EmailServer;
        var portStr = settings.EmailPort;
        var senderEmail = settings.EmailSenderEmail;
        var senderPassword = encryptionService.Decrypt(settings.EmailSenderPassword) ?? string.Empty;
        var useSsl = settings.EmailUseSSL;
        var receiversConfig = settings.EmailReceiverEmails?.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()) ?? [];
        
        var receiverEmails = new List<string>(receiversConfig);

        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(senderEmail) || receiverEmails.Count == 0)
        {
            logger.LogWarning("Email configuration is incomplete or no receivers specified. Skipping backup upload.");
            return;
        }

        try
        {
            logger.LogInformation("Sending database backup via Email...");
            
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress($"{boardX.OrganizationName} Backup", senderEmail));
            
            foreach (var email in receiverEmails)
            {
                message.To.Add(new MailboxAddress("", email));
            }

            message.Subject = $"Database Backup {DateTime.Now:yyyy-MM-dd}";
            
            var bodyBuilder = new BodyBuilder
            {
                TextBody = "Please find the attached database backup for today."
            };

            bodyBuilder.Attachments.Add(dbFilePath);
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            var options = useSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            
            await client.ConnectAsync(server, portStr, options, cancellationToken);
            await client.AuthenticateAsync(senderEmail, senderPassword, cancellationToken);
            await client.SendAsync(new SendRequest(message), cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            
            logger.LogInformation("Database backup sent successfully via Email.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while sending backup via Email.");
        }
    }
}
