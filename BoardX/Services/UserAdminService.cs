using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public record UserDeletionImpact(int Assigned, int Private);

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

    // What deleting the user touches: items assigned to them move to someone else; their private items can't be handed
    // over without exposing them, so those go with the account.
    public async Task<UserDeletionImpact> GetDeletionImpactAsync(int userId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is null) return new(0, 0);
        return new(
            await db.KanbanTasks.CountAsync(t => t.UserId == userId && !t.IsPrivate),
            await db.KanbanTasks.CountAsync(t => t.IsPrivate && t.OwnerId == userId));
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

    public async Task<UserResult> DeleteAsync(int userId, int actorId, int? reassignToId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return UserResult.Fail("User not found.");

        var otherAdmins = await db.Users.CountAsync(u => u.Role == UserRole.Admin && u.Id != userId);
        if (UserRules.DeleteError(user.Role, user.IsBootstrapAdmin, userId == actorId, otherAdmins) is { } error) return UserResult.Fail(error);

        var items = await db.KanbanTasks.Where(t => t.UserId == userId && !t.IsPrivate).ToListAsync();
        var target = reassignToId is { } id ? await db.Users.FirstOrDefaultAsync(u => u.Id == id) : null;
        if (UserRules.ReassignError(items.Count, reassignToId, userId, target is not null) is { } reassignError) return UserResult.Fail(reassignError);

        await using var tx = await db.Database.BeginTransactionAsync();

        foreach (var item in items)
        {
            db.TaskActivities.Add(new TaskActivity { TaskId = item.Id, UserId = actorId, Kind = ActivityKinds.Assignee, OldValue = user.Name, NewValue = target!.Name });
            item.UserId = target.Id;
        }

        // Private items go with their owner; anything filed under one keeps existing, just without that parent.
        var privateIds = await db.KanbanTasks.Where(t => t.IsPrivate && t.OwnerId == userId).Select(t => t.Id).ToListAsync();
        if (privateIds.Count > 0)
        {
            foreach (var child in await db.KanbanTasks.Where(t => t.ParentId != null && privateIds.Contains(t.ParentId.Value) && !privateIds.Contains(t.Id)).ToListAsync())
            {
                child.ParentId = null;
            }
        }
        await db.SaveChangesAsync();

        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Deleted, user.Role, null));
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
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
