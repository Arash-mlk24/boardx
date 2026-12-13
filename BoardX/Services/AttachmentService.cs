using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class AttachmentService(IDbContextFactory<AppDbContext> factory)
{
    private static Task<UserRole> RoleOfAsync(AppDbContext db, int userId) =>
        db.Users.Where(u => u.Id == userId).Select(u => u.Role).FirstOrDefaultAsync();

    // Metadata only: item files (CommentId null) and comment files together, oldest first.
    public async Task<List<Attachment>> GetForTaskAsync(int taskId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(viewerId, await RoleOfAsync(db, viewerId))) return [];

        return await db.Attachments
            .Include(a => a.User)
            .Where(a => a.TaskId == taskId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();
    }

    // An item's own files need edit rights on the item. A comment's files can only be added by that comment's author.
    public async Task<TaskSaveResult> AddAsync(int taskId, int? commentId, PendingFile file, int actorId)
    {
        var name = AttachmentTypes.SafeName(file.Name);
        if (AttachmentTypes.Validate(name, file.Data, out var contentType) is { } error) return TaskSaveResult.Fail(error);

        await using var db = await factory.CreateDbContextAsync();
        var role = await RoleOfAsync(db, actorId);
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(actorId, role)) return TaskSaveResult.Fail("Task not found.");

        if (commentId is { } cid)
        {
            if (!await db.TaskComments.AnyAsync(c => c.Id == cid && c.TaskId == taskId && c.UserId == actorId))
                return TaskSaveResult.Fail("You cannot attach files here.");
        }
        else if (!task.CanEdit(actorId, role))
        {
            return TaskSaveResult.Fail("You cannot attach files here.");
        }

        if (await db.Attachments.CountAsync(a => a.TaskId == taskId) >= AttachmentTypes.MaxPerItem)
            return TaskSaveResult.Fail("This item has too many attachments.");

        var attachment = new Attachment
        {
            TaskId = taskId, CommentId = commentId, UserId = actorId,
            FileName = name, ContentType = contentType, Size = file.Data.Length,
            Blob = new AttachmentBlob { Data = file.Data }
        };
        db.Attachments.Add(attachment);
        if (commentId is null) db.TaskActivities.Add(Activity(taskId, actorId, null, name));
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(attachment.Id);
    }

    // Only the person who attached a file removes it.
    public async Task<bool> RemoveAsync(int id, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var attachment = await db.Attachments.FirstOrDefaultAsync(a => a.Id == id && a.UserId == actorId);
        if (attachment is null) return false;

        if (attachment.CommentId is null) db.TaskActivities.Add(Activity(attachment.TaskId, actorId, attachment.FileName, null));
        db.Attachments.Remove(attachment);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<(Attachment Attachment, byte[] Data)?> GetFileAsync(int id, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var attachment = await db.Attachments.Include(a => a.Blob).FirstOrDefaultAsync(a => a.Id == id);
        if (attachment?.Blob is null) return null;

        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == attachment.TaskId);
        if (task is null || !task.CanView(viewerId, await RoleOfAsync(db, viewerId))) return null;
        return (attachment, attachment.Blob.Data);
    }

    private static TaskActivity Activity(int taskId, int userId, string? oldName, string? newName) =>
        new() { TaskId = taskId, UserId = userId, Kind = ActivityKinds.Attachment, OldValue = oldName, NewValue = newName };
}
