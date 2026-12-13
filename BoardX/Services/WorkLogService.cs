using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class WorkLogService(IDbContextFactory<AppDbContext> factory)
{
    private static Task<UserRole> RoleOfAsync(AppDbContext db, int userId) =>
        db.Users.Where(u => u.Id == userId).Select(u => u.Role).FirstOrDefaultAsync();

    public async Task<List<WorkLog>> GetForTaskAsync(int taskId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var role = await RoleOfAsync(db, viewerId);
        if (!RoleAccess.Can(role, Permission.LogTime)) return [];

        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(viewerId, role)) return [];

        return await db.WorkLogs
            .Include(w => w.User)
            .Where(w => w.TaskId == taskId)
            .OrderByDescending(w => w.StartedAt)
            .ToListAsync();
    }

    public async Task<TaskSaveResult> AddAsync(int taskId, DateTime start, DateTime end, string note, int actorId)
    {
        note = note.Trim();
        if (WorkLogRules.Validate(start, end, note) is { } error) return TaskSaveResult.Fail(error);

        await using var db = await factory.CreateDbContextAsync();
        if (await EditableTaskAsync(db, taskId, actorId) is null) return TaskSaveResult.Fail("You cannot log time on this task.");

        var log = new WorkLog { TaskId = taskId, UserId = actorId, StartedAt = start, EndedAt = end, Note = note };
        db.WorkLogs.Add(log);
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(log.Id);
    }

    // Only the author changes or removes an entry; the report is read-only for everyone.
    public async Task<TaskSaveResult> UpdateAsync(int id, DateTime start, DateTime end, string note, int actorId)
    {
        note = note.Trim();
        if (WorkLogRules.Validate(start, end, note) is { } error) return TaskSaveResult.Fail(error);

        await using var db = await factory.CreateDbContextAsync();
        var log = await db.WorkLogs.FirstOrDefaultAsync(w => w.Id == id && w.UserId == actorId);
        if (log is null || await EditableTaskAsync(db, log.TaskId, actorId) is null) return TaskSaveResult.Fail("You cannot change this entry.");

        log.StartedAt = start;
        log.EndedAt = end;
        log.Note = note;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(log.Id);
    }

    public async Task<bool> DeleteAsync(int id, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!RoleAccess.Can(await RoleOfAsync(db, actorId), Permission.LogTime)) return false;
        return await db.WorkLogs.Where(w => w.Id == id && w.UserId == actorId).ExecuteDeleteAsync() > 0;
    }

    // From and to are whole days, both included.
    public async Task<TimeSummary?> GetReportAsync(DateTime from, DateTime to, int? userId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var role = await RoleOfAsync(db, viewerId);
        if (!RoleAccess.Can(role, Permission.ViewTimeReport)) return null;

        var start = from.Date;
        var end = to.Date.AddDays(1);
        var query = db.WorkLogs
            .Include(w => w.User)
            .Include(w => w.Task!).ThenInclude(t => t.Board)
            .Include(w => w.Task!).ThenInclude(t => t.Shares)
            .Where(w => w.StartedAt >= start && w.StartedAt < end);
        if (userId is { } id) query = query.Where(w => w.UserId == id);

        var logs = await query.OrderByDescending(w => w.StartedAt).ToListAsync();

        // Admins get no special access to private items: their hours count, their titles stay hidden.
        var rows = logs.Select(w => new TimeReportRow(w, w.Task!.CanView(viewerId, role))).ToList();
        return new TimeSummary(rows, WorkLogRules.ByPerson(logs));
    }

    private static async Task<KanbanTask?> EditableTaskAsync(AppDbContext db, int taskId, int actorId)
    {
        var role = await RoleOfAsync(db, actorId);
        if (!RoleAccess.Can(role, Permission.LogTime)) return null;
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        return task is not null && task.CanEdit(actorId, role) ? task : null;
    }
}

public record TimeReportRow(WorkLog Log, bool CanViewItem);

public record TimeSummary(List<TimeReportRow> Rows, IReadOnlyList<PersonTime> People)
{
    public int TotalMinutes => People.Sum(p => p.Minutes);
}
