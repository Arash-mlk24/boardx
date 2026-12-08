using BoardX.Data;
using BoardX.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Configuration;

public static class AdminBootstrapper
{
    private const int MinPasswordLength = 8;

    public static async Task EnsureAdminAsync(AppDbContext db, BoardXOptions options, ILogger logger)
    {
        var admin = await db.Users.FirstOrDefaultAsync(u => u.IsBootstrapAdmin);
        var hasCredentials = options.AdminUsername is not null && options.AdminPassword is not null;

        if (admin is not null)
        {
            if (!options.AdminReset) return;
            if (!hasCredentials)
                throw new InvalidOperationException(
                    "BOARDX_ADMIN_RESET=true requires BOARDX_ADMIN_USERNAME and BOARDX_ADMIN_PASSWORD.");

            ValidatePassword(options.AdminPassword!);
            admin.Username = options.AdminUsername!;
            admin.Role = UserRole.Admin;
            admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, options.AdminPassword!);
            await db.SaveChangesAsync();
            logger.LogWarning("Admin '{Username}' was reset from environment variables. Remove BOARDX_ADMIN_RESET now.",
                admin.Username);
            return;
        }

        if (!hasCredentials)
            throw new InvalidOperationException(
                "No admin account exists. Set BOARDX_ADMIN_USERNAME and BOARDX_ADMIN_PASSWORD to create one.");

        ValidatePassword(options.AdminPassword!);

        // An existing user with the same username (e.g. created before bootstrap existed) is promoted instead of duplicated.
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == options.AdminUsername);
        if (user is null)
        {
            user = new User { Username = options.AdminUsername!, Name = options.AdminUsername! };
            db.Users.Add(user);
        }

        user.Role = UserRole.Admin;
        user.IsBootstrapAdmin = true;
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, options.AdminPassword!);
        await db.SaveChangesAsync();
        logger.LogInformation("Created admin account '{Username}'.", user.Username);
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < MinPasswordLength)
            throw new InvalidOperationException(
                $"BOARDX_ADMIN_PASSWORD must be at least {MinPasswordLength} characters.");
    }
}
