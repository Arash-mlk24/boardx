using BoardX.Data;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class KanbanService(IDbContextFactory<AppDbContext> factory, NotifierService notifierService)
{
    public async Task<List<KanbanTask>> GetTasksAsync(int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.KanbanTasks
            .Include(t => t.User)
            .Include(t => t.AssociatedUsers)
            .Include(t => t.Documents)
            .Include(t => t.Shares)
            .Where(t => !t.IsPrivate || t.OwnerId == viewerId || t.Shares.Any(s => s.UserId == viewerId))
            .OrderBy(t => t.DisplayOrder)
            .ToListAsync();
    }

    public async Task UpdateTaskOrdersAsync(KanbanTaskStatus status, List<int> orderedTaskIds, int actorId, string? currentUsername = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var tasksToUpdate = await db.KanbanTasks
            .Include(t => t.User)
            .Include(t => t.AssociatedUsers)
            .Include(t => t.Shares)
            .Where(t => orderedTaskIds.Contains(t.Id))
            .ToListAsync();

        for (int i = 0; i < orderedTaskIds.Count; i++)
        {
            var t = tasksToUpdate.FirstOrDefault(x => x.Id == orderedTaskIds[i]);
            if (t is null || !t.CanEdit(actorId)) continue;

            bool statusChanged = t.Status != status;
            t.Status = status;
            t.DisplayOrder = i;

            if (statusChanged && (status == KanbanTaskStatus.Review || status == KanbanTaskStatus.Done))
            {
                await notifierService.NotifyTaskStatusChangeAsync(t, t.User?.Name ?? "Unknown", t.User, currentUsername);
            }
        }
        await db.SaveChangesAsync();
    }

    public async Task CreateTaskAsync(KanbanTask task, List<int> documentIds, List<int> associatedUserIds,
        List<TaskShare> shares, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (documentIds.Count > 0)
        {
            task.Documents = await db.Documents.Where(d => documentIds.Contains(d.Id)).ToListAsync();
        }

        if (task.IsPrivate)
        {
            task.OwnerId = actorId;
            task.UserId = actorId;
            task.Shares = await BuildSharesAsync(db, shares, actorId);
        }
        else
        {
            task.OwnerId = null;
            if (associatedUserIds.Count > 0)
            {
                task.AssociatedUsers = await db.Users.Where(u => associatedUserIds.Contains(u.Id)).ToListAsync();
            }
        }

        db.KanbanTasks.Add(task);
        await db.SaveChangesAsync();
    }

    public async Task<bool> UpdateTaskAsync(KanbanTask task, List<int> documentIds, List<int> associatedUserIds,
        List<TaskShare> shares, int actorId, string? currentUsername = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var existing = await db.KanbanTasks
            .Include(t => t.Documents)
            .Include(t => t.User)
            .Include(t => t.AssociatedUsers)
            .Include(t => t.Shares)
            .FirstAsync(t => t.Id == task.Id);

        if (!existing.CanEdit(actorId)) return false;

        bool statusChanged = existing.Status != task.Status;
        bool isReviewOrDone = task.Status == KanbanTaskStatus.Review || task.Status == KanbanTaskStatus.Done;
        bool canManage = existing.CanManage(actorId);

        existing.Title = task.Title;
        existing.Description = task.Description;
        existing.EstimatedDeliveryDate = task.EstimatedDeliveryDate;
        existing.Status = task.Status;
        existing.Priority = task.Priority;
        existing.Documents = await db.Documents.Where(d => documentIds.Contains(d.Id)).ToListAsync();

        if (canManage)
        {
            existing.IsPrivate = task.IsPrivate;
            if (task.IsPrivate)
            {
                existing.OwnerId ??= actorId;
                existing.UserId = existing.OwnerId.Value;
                existing.AssociatedUsers.Clear();
                await SyncSharesAsync(db, existing, shares);
            }
            else
            {
                existing.OwnerId = null;
                existing.Shares.Clear();
                existing.UserId = task.UserId;
                existing.AssociatedUsers = await db.Users.Where(u => associatedUserIds.Contains(u.Id)).ToListAsync();
            }
        }

        await db.SaveChangesAsync();

        if (statusChanged && isReviewOrDone)
        {
            var user = existing.UserId == task.UserId ? existing.User : await db.Users.FindAsync(existing.UserId);
            await notifierService.NotifyTaskStatusChangeAsync(existing, user?.Name ?? "Unknown", user, currentUsername);
        }

        return true;
    }

    public async Task<bool> DeleteTaskAsync(int taskId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanManage(actorId)) return false;

        db.KanbanTasks.Remove(task);
        await db.SaveChangesAsync();
        return true;
    }

    private static async Task<List<TaskShare>> BuildSharesAsync(AppDbContext db, List<TaskShare> requested, int ownerId)
    {
        var ids = requested.Select(r => r.UserId).Where(id => id != ownerId).Distinct().ToList();
        var validIds = await db.Users.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToListAsync();
        return requested
            .Where(r => validIds.Contains(r.UserId))
            .GroupBy(r => r.UserId)
            .Select(g => new TaskShare { UserId = g.Key, Permission = g.Last().Permission })
            .ToList();
    }

    private static async Task SyncSharesAsync(AppDbContext db, KanbanTask task, List<TaskShare> requested)
    {
        var wanted = await BuildSharesAsync(db, requested, task.OwnerId ?? 0);

        foreach (var stale in task.Shares.Where(s => wanted.All(w => w.UserId != s.UserId)).ToList())
        {
            task.Shares.Remove(stale);
            db.TaskShares.Remove(stale);
        }

        foreach (var share in wanted)
        {
            var current = task.Shares.FirstOrDefault(s => s.UserId == share.UserId);
            if (current is null) task.Shares.Add(share);
            else current.Permission = share.Permission;
        }
    }

    public async Task<List<User>> GetUsersAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.OrderBy(u => u.Name).ToListAsync();
    }

    public async Task<User?> GetUserByUsernameAsync(string username)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.FirstOrDefaultAsync(u => u.Username == username);
    }

    public async Task CreateUserAsync(User user)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    public async Task UpdateUserAsync(User user)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Users.Update(user);
        await db.SaveChangesAsync();
    }

    public async Task DeleteUserAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Users.Where(u => u.Id == id && !u.IsBootstrapAdmin).ExecuteDeleteAsync();
    }

    public async Task<SystemSetting> GetSystemSettingAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.SystemSettings.FirstOrDefaultAsync() ?? new SystemSetting();
    }
}
