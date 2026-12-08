using BoardX.Data;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class DailyBackupService(
    IServiceProvider serviceProvider,
    ILogger<DailyBackupService> logger,
    IConfiguration configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PerformBackupAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred while performing daily backup.");
            }

            await Task.Delay(TimeSpan.FromHours(12), stoppingToken);
        }
    }

    private async Task PerformBackupAsync(CancellationToken stoppingToken)
    {
        using var scope = serviceProvider.CreateScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        var strategies = scope.ServiceProvider.GetServices<IBackupStrategy>().ToArray();

        await using var db = await dbFactory.CreateDbContextAsync(stoppingToken);
        var settings = await db.SystemSettings.FirstOrDefaultAsync(stoppingToken) ?? new SystemSetting();

        var connectionString =
            configuration.GetConnectionString("DefaultConnection") ?? "Data Source=boardx.db";
        var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
        var dbFilePath = builder.DataSource;

        if (!File.Exists(dbFilePath))
        {
            logger.LogWarning("Database file {DbFilePath} not found.", dbFilePath);
            return;
        }

        var tempFileName = $"boardx_backup_{DateTime.Now:yyyyMMddHHmmss}.db";
        var tempBackupPath = Path.Combine(Path.GetTempPath(), tempFileName);

        try
        {
            var dbConnection = (Microsoft.Data.Sqlite.SqliteConnection)db.Database.GetDbConnection();
            await dbConnection.OpenAsync(stoppingToken);

            await using (var backupConnection =
                         new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempBackupPath}"))
            {
                dbConnection.BackupDatabase(backupConnection);
            }

            var notificationMethods = settings.ActiveNotificationMethods;
            var strategiesToExecute = new List<IBackupStrategy>();

            if (notificationMethods.Contains("Telegram"))
            {
                var telegramStrategy = strategies.OfType<TelegramBackupStrategy>().FirstOrDefault();
                if (telegramStrategy != null) strategiesToExecute.Add(telegramStrategy);
            }

            if (notificationMethods.Contains("Email"))
            {
                var emailStrategy = strategies.OfType<EmailBackupStrategy>().FirstOrDefault();
                if (emailStrategy != null) strategiesToExecute.Add(emailStrategy);
            }

            foreach (var strategy in strategiesToExecute)
            {
                try
                {
                    await strategy.SendBackupAsync(tempBackupPath, stoppingToken, settings);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error executing backup strategy {StrategyType}", strategy.GetType().Name);
                }
            }
        }
        finally
        {
            if (File.Exists(tempBackupPath))
            {
                File.Delete(tempBackupPath);
            }
        }
    }
}