using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

// Roles and board levels are read from the database each time, never trusted from the caller. A deleted or unknown
// user gets no boards.
public static class AccessLoader
{
    public static async Task<AccessContext> LoadAsync(AppDbContext db, int userId)
    {
        var user = await db.Users.Where(u => u.Id == userId).Select(u => new { u.Role, u.DeletedAt }).FirstOrDefaultAsync();
        if (user is null || user.DeletedAt is not null) return new AccessContext(userId, UserRole.Member, new Dictionary<int, BoardLevel>());

        var levels = await db.BoardMembers.Where(m => m.UserId == userId).ToDictionaryAsync(m => m.BoardId, m => m.Level);
        return new AccessContext(userId, user.Role, levels);
    }

    // Keeps only items on boards the person can see. Admins see every board.
    public static IQueryable<KanbanTask> OnVisibleBoards(this IQueryable<KanbanTask> items, AccessContext access)
    {
        if (access.IsAdmin) return items;
        var boardIds = access.MemberBoardIds.ToList();
        return items.Where(t => boardIds.Contains(t.BoardId));
    }

    public static IQueryable<Sprint> OnVisibleBoards(this IQueryable<Sprint> sprints, AccessContext access)
    {
        if (access.IsAdmin) return sprints;
        var boardIds = access.MemberBoardIds.ToList();
        return sprints.Where(s => boardIds.Contains(s.BoardId));
    }

    public static IQueryable<Board> OnVisibleBoards(this IQueryable<Board> boards, AccessContext access)
    {
        if (access.IsAdmin) return boards;
        var boardIds = access.MemberBoardIds.ToList();
        return boards.Where(b => boardIds.Contains(b.Id));
    }

    // Whether this person could see items on the board: used before putting them on an item as assignee, associate or sharee.
    public static async Task<HashSet<int>> UsersWithAccessAsync(AppDbContext db, int boardId, IEnumerable<int> userIds)
    {
        var ids = userIds.Distinct().ToList();
        var members = await db.BoardMembers.Where(m => m.BoardId == boardId && ids.Contains(m.UserId)).Select(m => m.UserId).ToListAsync();
        var admins = await db.Users.Where(u => ids.Contains(u.Id) && u.Role == UserRole.Admin && u.DeletedAt == null).Select(u => u.Id).ToListAsync();
        return members.Concat(admins).ToHashSet();
    }
}
