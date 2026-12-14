using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public record UserResult(bool Success, string? Error)
{
    public static UserResult Ok() => new(true, null);
    public static UserResult Fail(string error) => new(false, error);
}

// Creating, editing and deleting users, kept apart from the board service so every role change is checked and logged here.
public class UserAdminService(IDbContextFactory<AppDbContext> factory)
{
    private const int MaxAuditEntries = 100;

    public async Task<List<UserAuditEntry>> GetAuditAsync(int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is null) return [];
        return await db.UserAudit.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(MaxAuditEntries).ToListAsync();
    }

    // Deleting a user also deletes the items assigned to them (and, with them, their comments, time and files).
    public async Task<int> CountAssignedItemsAsync(int userId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await ActorAsync(db, actorId) is null ? 0 : await db.KanbanTasks.CountAsync(t => t.UserId == userId);
    }

    public async Task<UserResult> CreateAsync(string name, string username, string email, UserRole role, string password, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        name = name.Trim();
        username = username.Trim();
        if (name.Length == 0 || username.Length == 0) return UserResult.Fail("Name and Username are required.");
        if (string.IsNullOrWhiteSpace(password)) return UserResult.Fail("Password is required for new users.");
        if (await db.Users.AnyAsync(u => u.Username == username)) return UserResult.Fail("Username is already taken.");

        var user = new User { Name = name, Username = username, Email = email.Trim(), Role = role };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Created, null, role));
        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    public async Task<UserResult> UpdateAsync(int userId, string name, string username, string email, UserRole role, string? newPassword, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return UserResult.Fail("User not found.");

        name = name.Trim();
        username = username.Trim();
        if (name.Length == 0 || username.Length == 0) return UserResult.Fail("Name and Username are required.");
        if (user.IsBootstrapAdmin && username != user.Username) return UserResult.Fail("The first admin's username is set from the environment.");
        if (await db.Users.AnyAsync(u => u.Username == username && u.Id != userId)) return UserResult.Fail("Username is already taken.");

        var oldRole = user.Role;
        if (oldRole != role)
        {
            var otherAdmins = await db.Users.CountAsync(u => u.Role == UserRole.Admin && u.Id != userId);
            if (UserRules.RoleChangeError(oldRole, role, user.IsBootstrapAdmin, otherAdmins) is { } error) return UserResult.Fail(error);
        }

        user.Name = name;
        user.Username = username;
        user.Email = email.Trim();
        user.Role = role;
        if (!string.IsNullOrWhiteSpace(newPassword)) user.PasswordHash = new PasswordHasher<User>().HashPassword(user, newPassword);
        if (oldRole != role) db.UserAudit.Add(Entry(actor, user, UserAuditKinds.RoleChanged, oldRole, role));

        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    public async Task<UserResult> DeleteAsync(int userId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return UserResult.Fail("User not found.");

        var otherAdmins = await db.Users.CountAsync(u => u.Role == UserRole.Admin && u.Id != userId);
        if (UserRules.DeleteError(user.Role, user.IsBootstrapAdmin, userId == actorId, otherAdmins) is { } error) return UserResult.Fail(error);

        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Deleted, user.Role, null));
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    private static async Task<User?> ActorAsync(AppDbContext db, int actorId)
    {
        var actor = await db.Users.FirstOrDefaultAsync(u => u.Id == actorId);
        return actor is not null && RoleAccess.Can(actor.Role, Permission.ManageUsers) ? actor : null;
    }

    private static UserAuditEntry Entry(User actor, User target, string kind, UserRole? oldRole, UserRole? newRole) => new()
    {
        ActorId = actor.Id,
        ActorName = actor.Name,
        TargetId = target.Id,
        TargetName = target.Name,
        Kind = kind,
        OldRole = oldRole,
        NewRole = newRole
    };
}
