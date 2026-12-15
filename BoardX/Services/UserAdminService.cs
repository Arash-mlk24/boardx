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

    // What deleting the user touches: items assigned to them move to someone else. Their private items can't be handed
    // over without exposing them, so those stay with the account, hidden, until it is restored.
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
        if (await UsernameErrorAsync(db, username, null) is { } taken) return UserResult.Fail(taken);

        var user = new User { Name = name, Username = username, Email = email.Trim(), Role = role };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        foreach (var board in await db.Boards.Where(b => b.AutoJoinNewUsers).Select(b => new { b.Id, b.DefaultLevel }).ToListAsync())
        {
            db.BoardMembers.Add(new BoardMember { BoardId = board.Id, User = user, Level = board.DefaultLevel });
        }
        await db.SaveChangesAsync();

        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Created, null, role));
        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    public async Task<UserResult> UpdateAsync(int userId, string name, string username, string email, UserRole role, string? newPassword, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
        if (user is null) return UserResult.Fail("User not found.");

        name = name.Trim();
        username = username.Trim();
        if (name.Length == 0 || username.Length == 0) return UserResult.Fail("Name and Username are required.");
        if (user.IsBootstrapAdmin && username != user.Username) return UserResult.Fail("The first admin's username is set from the environment.");
        if (await UsernameErrorAsync(db, username, userId) is { } taken) return UserResult.Fail(taken);

        var oldRole = user.Role;
        if (oldRole != role)
        {
            var otherAdmins = await db.Users.CountAsync(u => u.Role == UserRole.Admin && u.Id != userId && u.DeletedAt == null);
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

    // The account is hidden, not erased: it can't sign in or be picked, but its comments, time entries and files stay
    // where they are, and an admin can restore it. Items assigned to it move to someone else.
    public async Task<UserResult> DeleteAsync(int userId, int actorId, int? reassignToId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
        if (user is null) return UserResult.Fail("User not found.");

        var otherAdmins = await db.Users.CountAsync(u => u.Role == UserRole.Admin && u.Id != userId && u.DeletedAt == null);
        if (UserRules.DeleteError(user.Role, user.IsBootstrapAdmin, userId == actorId, otherAdmins) is { } error) return UserResult.Fail(error);

        var items = await db.KanbanTasks.Where(t => t.UserId == userId && !t.IsPrivate).ToListAsync();
        var target = reassignToId is { } id ? await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.DeletedAt == null) : null;
        if (UserRules.ReassignError(items.Count, reassignToId, userId, target is not null) is { } reassignError) return UserResult.Fail(reassignError);

        foreach (var item in items)
        {
            db.TaskActivities.Add(new TaskActivity { TaskId = item.Id, UserId = actorId, Kind = ActivityKinds.Assignee, OldValue = user.Name, NewValue = target!.Name });
            item.UserId = target.Id;
        }

        user.DeletedAt = DateTime.UtcNow;
        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Deleted, user.Role, null));
        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    public async Task<UserResult> RestoreAsync(int userId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is not { } actor) return UserResult.Fail("You can't manage users.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt != null);
        if (user is null) return UserResult.Fail("User not found.");

        user.DeletedAt = null;
        db.UserAudit.Add(Entry(actor, user, UserAuditKinds.Restored, null, user.Role));
        await db.SaveChangesAsync();
        return UserResult.Ok();
    }

    public async Task<List<User>> GetDeletedAsync(int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ActorAsync(db, actorId) is null) return [];
        return await db.Users.Where(u => u.DeletedAt != null).OrderByDescending(u => u.DeletedAt).ToListAsync();
    }

    // A deleted account keeps its username, so a new one can't take it over by accident.
    private static async Task<string?> UsernameErrorAsync(AppDbContext db, string username, int? exceptId)
    {
        var holder = await db.Users.Where(u => u.Username == username && u.Id != exceptId).Select(u => new { u.DeletedAt }).FirstOrDefaultAsync();
        if (holder is null) return null;
        return holder.DeletedAt is null ? "Username is already taken." : "That username belongs to a deleted account. Restore it instead.";
    }

    private static async Task<User?> ActorAsync(AppDbContext db, int actorId)
    {
        var actor = await db.Users.FirstOrDefaultAsync(u => u.Id == actorId);
        return actor is not null && actor.DeletedAt is null && RoleAccess.Can(actor.Role, Permission.ManageUsers) ? actor : null;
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
