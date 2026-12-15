using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public record BoardMemberRow(int UserId, string Name, string Username, UserRole Role, BoardLevel Level);

public record BoardPerson(int UserId, string Name, string Username, UserRole Role);

public record MemberRemovalImpact(int Assigned, int Private);

public record BoardResult(bool Success, string? Error)
{
    public static BoardResult Ok() => new(true, null);
    public static BoardResult Fail(string error) => new(false, error);
}

// Who is on a board and at which level. Every method rechecks that the actor manages the board.
public class BoardAdminService(IDbContextFactory<AppDbContext> factory)
{
    private const string NotAllowed = "You can't manage this board.";

    private static async Task<AccessContext?> ManagerOfAsync(AppDbContext db, int boardId, int actorId)
    {
        var access = await AccessLoader.LoadAsync(db, actorId);
        return access.CanManageBoard(boardId) && await db.Boards.AnyAsync(b => b.Id == boardId) ? access : null;
    }

    public async Task<List<BoardMemberRow>> GetMembersAsync(int boardId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is null) return [];

        return await db.BoardMembers
            .Where(m => m.BoardId == boardId && m.User.DeletedAt == null && m.User.Role != UserRole.Admin)
            .OrderByDescending(m => m.Level).ThenBy(m => m.User.Name)
            .Select(m => new BoardMemberRow(m.UserId, m.User.Name, m.User.Username, m.User.Role, m.Level))
            .ToListAsync();
    }

    // Admins already open every board, so they are never offered.
    public async Task<List<BoardPerson>> GetAddablePeopleAsync(int boardId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is null) return [];

        return await db.Users
            .Where(u => u.DeletedAt == null && u.Role != UserRole.Admin && !db.BoardMembers.Any(m => m.BoardId == boardId && m.UserId == u.Id))
            .OrderBy(u => u.Name)
            .Select(u => new BoardPerson(u.Id, u.Name, u.Username, u.Role))
            .ToListAsync();
    }

    // Who can take over the items of someone leaving: the other members and the admins.
    public async Task<List<BoardPerson>> GetHandoverCandidatesAsync(int boardId, int leavingId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is null) return [];

        return await db.Users
            .Where(u => u.DeletedAt == null && u.Id != leavingId && (u.Role == UserRole.Admin || db.BoardMembers.Any(m => m.BoardId == boardId && m.UserId == u.Id)))
            .OrderBy(u => u.Name)
            .Select(u => new BoardPerson(u.Id, u.Name, u.Username, u.Role))
            .ToListAsync();
    }

    public async Task<BoardResult> AddMembersAsync(int boardId, IReadOnlyCollection<int> userIds, BoardLevel level, int actorId)
    {
        if (!Enum.IsDefined(level)) return BoardResult.Fail("Choose a valid option.");
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is null) return BoardResult.Fail(NotAllowed);

        var ids = userIds.Distinct().ToList();
        var valid = await db.Users.Where(u => ids.Contains(u.Id) && u.DeletedAt == null && u.Role != UserRole.Admin).Select(u => u.Id).ToListAsync();
        var existing = await db.BoardMembers.Where(m => m.BoardId == boardId && ids.Contains(m.UserId)).Select(m => m.UserId).ToListAsync();
        foreach (var id in valid.Except(existing)) db.BoardMembers.Add(new BoardMember { BoardId = boardId, UserId = id, Level = level });
        await db.SaveChangesAsync();
        return BoardResult.Ok();
    }

    public async Task<BoardResult> SetLevelAsync(int boardId, int userId, BoardLevel level, int actorId)
    {
        if (!Enum.IsDefined(level)) return BoardResult.Fail("Choose a valid option.");
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is not { } actor) return BoardResult.Fail(NotAllowed);

        var member = await db.BoardMembers.FirstOrDefaultAsync(m => m.BoardId == boardId && m.UserId == userId);
        if (member is null) return BoardResult.Fail("User not found.");

        var others = await db.BoardMembers.CountAsync(m => m.BoardId == boardId && m.UserId != userId && m.Level == BoardLevel.Manager && m.User.DeletedAt == null);
        if (BoardMemberRules.LastManagerError(actor.IsAdmin, member.Level, level, others) is { } error) return BoardResult.Fail(error);

        member.Level = level;
        await db.SaveChangesAsync();
        return BoardResult.Ok();
    }

    // Their open items on this board, and the private ones they own there that nobody else can hand over.
    public async Task<MemberRemovalImpact> GetRemovalImpactAsync(int boardId, int userId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is null) return new(0, 0);

        return new(await db.KanbanTasks.CountAsync(t => t.BoardId == boardId && t.UserId == userId && !t.IsPrivate),
                   await db.KanbanTasks.CountAsync(t => t.BoardId == boardId && t.IsPrivate && t.OwnerId == userId));
    }

    // Their items go to someone who stays on the board; they also leave every item's associates and shares here.
    public async Task<BoardResult> RemoveMemberAsync(int boardId, int userId, int? handoverId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await ManagerOfAsync(db, boardId, actorId) is not { } actor) return BoardResult.Fail(NotAllowed);

        var member = await db.BoardMembers.Include(m => m.User).FirstOrDefaultAsync(m => m.BoardId == boardId && m.UserId == userId);
        if (member is null) return BoardResult.Fail("User not found.");

        var others = await db.BoardMembers.CountAsync(m => m.BoardId == boardId && m.UserId != userId && m.Level == BoardLevel.Manager && m.User.DeletedAt == null);
        if (BoardMemberRules.LastManagerError(actor.IsAdmin, member.Level, null, others) is { } lastError) return BoardResult.Fail(lastError);

        var items = await db.KanbanTasks.Where(t => t.BoardId == boardId && t.UserId == userId && !t.IsPrivate).ToListAsync();
        var target = handoverId is { } id && id != userId ? await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.DeletedAt == null) : null;
        var targetHasAccess = target is not null && (await AccessLoader.UsersWithAccessAsync(db, boardId, [target.Id])).Contains(target.Id);
        if (BoardMemberRules.HandoverError(items.Count, handoverId, userId, targetHasAccess) is { } handoverError) return BoardResult.Fail(handoverError);

        foreach (var item in items)
        {
            db.TaskActivities.Add(new TaskActivity { TaskId = item.Id, UserId = actorId, Kind = ActivityKinds.Assignee, OldValue = member.User.Name, NewValue = target!.Name });
            item.UserId = target.Id;
        }

        var associated = await db.KanbanTasks.Include(t => t.AssociatedUsers).Where(t => t.BoardId == boardId && t.AssociatedUsers.Any(u => u.Id == userId)).ToListAsync();
        foreach (var item in associated) item.AssociatedUsers.Remove(item.AssociatedUsers.First(u => u.Id == userId));
        await db.TaskShares.Where(s => s.UserId == userId && s.Task.BoardId == boardId).ExecuteDeleteAsync();

        db.BoardMembers.Remove(member);
        await db.SaveChangesAsync();
        return BoardResult.Ok();
    }
}
