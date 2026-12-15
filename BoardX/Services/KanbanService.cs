using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class KanbanService(IDbContextFactory<AppDbContext> factory, NotifierService notifierService)
{
    private const string NoSprintRights = "You can't manage sprints on this board.";
    private const string ViewOnlyBoard = "You can only view this board.";
    private const string PeopleNeedBoard = "Everyone on an item needs access to its board.";

    private static bool CanPlanSprints(AccessContext access, int boardId) =>
        RoleAccess.Can(access.Role, Permission.ManageSprints) && access.Can(BoardPermission.PlanSprints, boardId);

    // The page asks once and keeps the answer for its checks; the service always rereads it from the database.
    public async Task<AccessContext> GetAccessAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await AccessLoader.LoadAsync(db, userId);
    }

    private static async Task<string?> ValidatePeopleAsync(AppDbContext db, int boardId, IEnumerable<int> userIds)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return null;
        var allowed = await AccessLoader.UsersWithAccessAsync(db, boardId, ids);
        return ids.All(allowed.Contains) ? null : PeopleNeedBoard;
    }

    public async Task<List<KanbanTask>> GetTasksAsync(int viewerId, int? boardId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        var viewableTypes = RoleAccess.TypesFor(access.Role, ItemAction.View);
        var query = db.KanbanTasks
            .Include(t => t.User)
            .Include(t => t.AssociatedUsers)
            .Include(t => t.Documents)
            .Include(t => t.Shares)
            .Include(t => t.Board)
            .Include(t => t.Sprint)
            .Include(t => t.Labels)
            .Include(t => t.BlockedBy).ThenInclude(b => b.Board)
            .Include(t => t.MergeRequests)
            .Include(t => t.Parent).ThenInclude(p => p!.Board)
            .Include(t => t.Children).ThenInclude(c => c.Shares)
            .Include(t => t.Children).ThenInclude(c => c.Board)
            .AsSplitQuery()
            .OnVisibleBoards(access)
            .Where(t => viewableTypes.Contains(t.Type))
            .Where(t => !t.IsPrivate || t.OwnerId == viewerId || t.Shares.Any(s => s.UserId == viewerId));

        if (boardId is { } id) query = query.Where(t => t.BoardId == id);

        return await query.OrderBy(t => t.DisplayOrder).ToListAsync();
    }

    public async Task<List<TaskActivity>> GetActivityAsync(int taskId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(await AccessLoader.LoadAsync(db, viewerId))) return [];

        return await db.TaskActivities
            .Include(a => a.User)
            .Where(a => a.TaskId == taskId)
            .OrderByDescending(a => a.CreatedAt)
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

        var access = await AccessLoader.LoadAsync(db, actorId);
        var changedParents = new HashSet<int>();
        var notify = new List<KanbanTask>();

        for (int i = 0; i < orderedTaskIds.Count; i++)
        {
            var t = tasksToUpdate.FirstOrDefault(x => x.Id == orderedTaskIds[i]);
            if (t is null || !t.CanEdit(access)) continue;

            if (!BoardLists.Supports(status, t.Type)) continue;

            if (t.Status != status)
            {
                Log(db, t.Id, actorId, ActivityKinds.Status, t.Status.ToString(), status.ToString());
                t.Status = status;
                t.StatusSetByRollup = false;
                if (t.ParentId is { } parentId) changedParents.Add(parentId);
                if (status is KanbanTaskStatus.Review or KanbanTaskStatus.Done) notify.Add(t);
            }
            t.DisplayOrder = i;
        }
        await db.SaveChangesAsync();

        foreach (var parentId in changedParents) await RollUpAndNotifyAsync(db, parentId, actorId);

        foreach (var t in notify)
        {
            await notifierService.NotifyTaskStatusChangeAsync(t, t.User?.Name ?? "Unknown", t.User, currentUsername);
            await NotifyFilerAsync(db, t, actorId, movedByPerson: true);
        }
    }

    // Applies one change to several items. Each item is checked like a single edit would be: the ones that can't take
    // it are skipped with a reason and the rest are still updated.
    public async Task<BulkResult> BulkUpdateAsync(IReadOnlyCollection<int> taskIds, BulkKind kind, int value, int actorId, string? currentUsername = null)
    {
        var ids = taskIds.Distinct().Take(BulkRules.MaxItems).ToList();
        if (ids.Count == 0) return new BulkResult(0, 0, [], null);

        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var tasks = await db.KanbanTasks
            .Include(t => t.Board).Include(t => t.User).Include(t => t.Shares).Include(t => t.Children)
            .Include(t => t.Labels).Include(t => t.AssociatedUsers)
            .Where(t => ids.Contains(t.Id))
            .ToListAsync();
        tasks = tasks.Where(t => t.CanView(access)).OrderBy(t => t.Id).ToList();

        User? assignee = null;
        Sprint? sprint = null;
        Label? label = null;
        switch (kind)
        {
            case BulkKind.Status when !Enum.IsDefined((KanbanTaskStatus)value):
            case BulkKind.Priority when !Enum.IsDefined((KanbanTaskPriority)value):
                return new BulkResult(0, 0, [], "Choose a valid option.");
            case BulkKind.Assignee:
                assignee = await db.Users.FirstOrDefaultAsync(u => u.Id == value && u.DeletedAt == null);
                if (assignee is null) return new BulkResult(0, 0, [], "User not found.");
                break;
            case BulkKind.Sprint when value != 0:
                sprint = await db.Sprints.FirstOrDefaultAsync(x => x.Id == value);
                if (sprint is null) return new BulkResult(0, 0, [], "Sprint not found.");
                if (sprint.State == SprintState.Closed) return new BulkResult(0, 0, [], "This sprint is closed.");
                break;
            case BulkKind.AddLabel:
                label = await db.Labels.FirstOrDefaultAsync(l => l.Id == value);
                if (label is null) return new BulkResult(0, 0, [], "Label not found.");
                break;
        }

        var updated = 0;
        var skipped = new List<BulkSkip>();
        var changedParents = new HashSet<int>();
        var finished = new List<KanbanTask>();
        var sprintName = sprint?.Name;
        var assigneeBoards = new HashSet<int>();
        if (assignee is not null)
        {
            foreach (var boardId in tasks.Select(t => t.BoardId).Distinct())
            {
                if ((await AccessLoader.UsersWithAccessAsync(db, boardId, [assignee.Id])).Count > 0) assigneeBoards.Add(boardId);
            }
        }

        foreach (var t in tasks)
        {
            if (!t.CanEdit(access))
            {
                skipped.Add(new(t.Key, "You cannot edit this task."));
                continue;
            }
            if (kind == BulkKind.Assignee && !t.IsPrivate && !assigneeBoards.Contains(t.BoardId))
            {
                skipped.Add(new(t.Key, "They don't have access to this board."));
                continue;
            }
            if (BulkRules.SkipReason(kind, value, t.Type, t.IsPrivate, t.Children.Count > 0, t.BoardId, sprint?.BoardId) is { } reason)
            {
                skipped.Add(new(t.Key, reason));
                continue;
            }

            switch (kind)
            {
                case BulkKind.Status:
                    var status = (KanbanTaskStatus)value;
                    if (t.Status == status) continue;
                    Log(db, t.Id, actorId, ActivityKinds.Status, t.Status.ToString(), status.ToString());
                    t.Status = status;
                    t.StatusSetByRollup = false;
                    if (t.ParentId is { } parentId) changedParents.Add(parentId);
                    if (ReportFollowUp.IsFinishStatus(status)) finished.Add(t);
                    break;
                case BulkKind.Assignee:
                    if (t.UserId == value) continue;
                    Log(db, t.Id, actorId, ActivityKinds.Assignee, t.User?.Name, assignee!.Name);
                    t.UserId = value;
                    break;
                case BulkKind.Priority:
                    var priority = (KanbanTaskPriority)value;
                    if (t.Priority == priority) continue;
                    Log(db, t.Id, actorId, ActivityKinds.Priority, t.Priority.ToString(), priority.ToString());
                    t.Priority = priority;
                    break;
                case BulkKind.Sprint:
                    int? sprintId = value == 0 ? null : value;
                    if (t.SprintId == sprintId) continue;
                    Log(db, t.Id, actorId, ActivityKinds.Sprint, await SprintNameAsync(db, t.SprintId), sprintName);
                    t.SprintId = sprintId;
                    break;
                case BulkKind.AddLabel:
                    if (t.Labels.Any(l => l.Id == value)) continue;
                    var before = JoinNames(t.Labels.Select(l => l.Name));
                    t.Labels.Add(label!);
                    Log(db, t.Id, actorId, ActivityKinds.Labels, before, JoinNames(t.Labels.Select(l => l.Name)));
                    break;
            }
            updated++;
        }

        await db.SaveChangesAsync();

        foreach (var parentId in changedParents) await RollUpAndNotifyAsync(db, parentId, actorId);
        foreach (var t in finished)
        {
            await notifierService.NotifyTaskStatusChangeAsync(t, t.User?.Name ?? "Unknown", t.User, currentUsername);
            await NotifyFilerAsync(db, t, actorId, movedByPerson: true);
        }

        return new BulkResult(updated, skipped.Count, skipped, null);
    }

    public async Task<TaskSaveResult> CreateTaskAsync(KanbanTask task, List<int> documentIds, List<int> associatedUserIds,
        List<TaskShare> shares, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();

        var access = await AccessLoader.LoadAsync(db, actorId);
        var board = await db.Boards.FirstOrDefaultAsync(b => b.Id == task.BoardId && !b.IsArchived);
        if (board is null || !access.CanSee(board.Id)) return TaskSaveResult.Fail("Board not found.");
        if (!access.Can(BoardPermission.Create, board.Id)) return TaskSaveResult.Fail(ViewOnlyBoard);
        if (!RoleAccess.Can(access.Role, ItemAction.Create, task.Type)) return TaskSaveResult.Fail("Your role can't create this kind of item.");

        var people = task.IsPrivate ? shares.Select(x => x.UserId) : associatedUserIds.Append(task.UserId);
        if (await ValidatePeopleAsync(db, board.Id, people) is { } peopleError) return TaskSaveResult.Fail(peopleError);

        var parentError = await ValidateParentAsync(db, task.Type, task.ParentId, task.BoardId, null, actorId, access);
        if (parentError is not null) return TaskSaveResult.Fail(parentError);
        NormalizeTypeFields(task);
        task.Status = BoardLists.Nearest(task.Status, task.Type);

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
                task.AssociatedUsers = await db.Users.Where(u => associatedUserIds.Contains(u.Id) && u.DeletedAt == null).ToListAsync();
            }
        }

        var sprintError = await ValidateSprintFieldsAsync(db, task, hasChildren: false);
        if (sprintError is not null) return TaskSaveResult.Fail(sprintError);

        // The panel sends detached Label/KanbanTask stubs carrying only ids; swap in tracked rows.
        var labelIds = task.Labels.Select(l => l.Id).ToList();
        var blockerIds = task.BlockedBy.Select(b => b.Id).ToList();
        task.Labels = await db.Labels.Where(l => labelIds.Contains(l.Id)).ToListAsync();
        task.BlockedBy = await ViewableBlockersAsync(db, blockerIds, null, actorId, task.BoardId);

        task.Number = board.NextNumber++;
        task.Activities.Add(new TaskActivity { UserId = actorId, Kind = ActivityKinds.Created });
        db.KanbanTasks.Add(task);
        await db.SaveChangesAsync();

        if (task.ParentId is { } parentId) await RollUpAndNotifyAsync(db, parentId, actorId);
        return TaskSaveResult.Ok(task.Id);
    }

    public async Task<TaskSaveResult> UpdateTaskAsync(KanbanTask task, List<int> documentIds, List<int> associatedUserIds,
        List<TaskShare> shares, int actorId, string? currentUsername = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var existing = await db.KanbanTasks
            .Include(t => t.Documents)
            .Include(t => t.User)
            .Include(t => t.AssociatedUsers)
            .Include(t => t.Shares)
            .Include(t => t.Children)
            .Include(t => t.Labels)
            .Include(t => t.BlockedBy).ThenInclude(b => b.Board)
            .FirstAsync(t => t.Id == task.Id);

        var access = await AccessLoader.LoadAsync(db, actorId);
        if (!existing.CanEdit(access)) return TaskSaveResult.Fail("You cannot edit this task.");
        if (task.Type != existing.Type && !RoleAccess.Can(access.Role, ItemAction.Edit, task.Type)) return TaskSaveResult.Fail("Your role can't make this kind of item.");

        var blockerIds = task.BlockedBy.Select(b => b.Id).Distinct().ToList();
        if (blockerIds.Contains(existing.Id)) return TaskSaveResult.Fail("An item cannot block itself.");
        if (await WouldCycleAsync(db, existing.Id, blockerIds)) return TaskSaveResult.Fail("That would make two items wait for each other.");

        if (task.Type != existing.Type && existing.Children.Count > 0)
        {
            return TaskSaveResult.Fail("Remove this item's children before changing its type.");
        }

        var parentError = await ValidateParentAsync(db, task.Type, task.ParentId, task.BoardId, existing.Id, actorId, access);
        if (parentError is not null) return TaskSaveResult.Fail(parentError);
        NormalizeTypeFields(task);
        task.Status = BoardLists.Nearest(task.Status, task.Type);

        var board = await db.Boards.FirstOrDefaultAsync(b => b.Id == task.BoardId && !b.IsArchived);
        if (board is null || !access.CanSee(board.Id)) return TaskSaveResult.Fail("Board not found.");

        List<KanbanTask>? movingTree = null;
        if (existing.BoardId != board.Id)
        {
            if (!access.Can(BoardPermission.Create, board.Id)) return TaskSaveResult.Fail(ViewOnlyBoard);
            movingTree = await LoadTreeAsync(db, existing);
            var treePeople = movingTree.SelectMany(t => t.AssociatedUsers.Select(u => u.Id).Append(t.UserId).Concat(t.Shares.Select(x => x.UserId)));
            if (await ValidatePeopleAsync(db, board.Id, treePeople) is { } moveError) return TaskSaveResult.Fail(moveError);
        }

        bool statusChanged = existing.Status != task.Status;
        bool isReviewOrDone = task.Status is KanbanTaskStatus.Review or KanbanTaskStatus.Done;
        bool canManage = existing.CanManage(actorId);
        int? oldParentId = existing.ParentId;

        if (statusChanged) Log(db, existing.Id, actorId, ActivityKinds.Status, existing.Status.ToString(), task.Status.ToString());
        if (existing.Title != task.Title) Log(db, existing.Id, actorId, ActivityKinds.Title, existing.Title, task.Title);
        if (existing.Type != task.Type) Log(db, existing.Id, actorId, ActivityKinds.Type, existing.Type.ToString(), task.Type.ToString());
        if (existing.ParentId != task.ParentId)
        {
            Log(db, existing.Id, actorId, ActivityKinds.Parent, await KeyOfAsync(db, existing.ParentId), await KeyOfAsync(db, task.ParentId));
        }

        // A sprint belongs to one board: moving the item to another board sends it back to the backlog.
        if (existing.BoardId != task.BoardId) task.SprintId = null;
        var sprintError = await ValidateSprintFieldsAsync(db, task, existing.Children.Count > 0);
        if (sprintError is not null) return TaskSaveResult.Fail(sprintError);
        if (existing.SprintId != task.SprintId)
        {
            Log(db, existing.Id, actorId, ActivityKinds.Sprint, await SprintNameAsync(db, existing.SprintId), await SprintNameAsync(db, task.SprintId));
            existing.SprintId = task.SprintId;
        }
        if (existing.Estimate != task.Estimate)
        {
            Log(db, existing.Id, actorId, ActivityKinds.Estimate, existing.Estimate?.ToString(), task.Estimate?.ToString());
            existing.Estimate = task.Estimate;
        }

        if (movingTree is not null) await MoveTreeAsync(db, movingTree, board, actorId);

        existing.Title = task.Title;
        existing.Description = task.Description;
        existing.EstimatedDeliveryDate = task.EstimatedDeliveryDate;
        if (statusChanged)
        {
            existing.Status = task.Status;
            existing.StatusSetByRollup = false;
        }
        if (existing.Priority != task.Priority) Log(db, existing.Id, actorId, ActivityKinds.Priority, existing.Priority.ToString(), task.Priority.ToString());
        existing.Priority = task.Priority;
        existing.Type = task.Type;
        existing.ParentId = task.ParentId;
        existing.Discipline = task.Discipline;
        existing.IsBug = task.IsBug;
        existing.Documents = await db.Documents.Where(d => documentIds.Contains(d.Id)).ToListAsync();

        var labelIds = task.Labels.Select(l => l.Id).ToHashSet();
        if (!labelIds.SetEquals(existing.Labels.Select(l => l.Id)))
        {
            var labels = await db.Labels.Where(l => labelIds.Contains(l.Id)).ToListAsync();
            Log(db, existing.Id, actorId, ActivityKinds.Labels, JoinNames(existing.Labels.Select(l => l.Name)), JoinNames(labels.Select(l => l.Name)));
            existing.Labels = labels;
        }
        var blockers = await ViewableBlockersAsync(db, blockerIds, existing.Id, actorId, board.Id);
        if (!blockers.Select(b => b.Id).ToHashSet().SetEquals(existing.BlockedBy.Select(b => b.Id)))
        {
            Log(db, existing.Id, actorId, ActivityKinds.BlockedBy, JoinNames(existing.BlockedBy.Select(b => b.Key)), JoinNames(blockers.Select(b => b.Key)));
            existing.BlockedBy = blockers;
        }

        if (canManage)
        {
            existing.IsPrivate = task.IsPrivate;
            var newPeople = task.IsPrivate
                ? shares.Select(x => x.UserId).Except(existing.Shares.Select(x => x.UserId))
                : associatedUserIds.Except(existing.AssociatedUsers.Select(u => u.Id)).Concat(task.UserId == existing.UserId ? [] : [task.UserId]);
            if (await ValidatePeopleAsync(db, board.Id, newPeople) is { } newPeopleError) return TaskSaveResult.Fail(newPeopleError);

            if (task.IsPrivate)
            {
                existing.OwnerId ??= actorId;
                existing.UserId = existing.OwnerId.Value;
                existing.AssociatedUsers.Clear();
                await SyncSharesAsync(db, existing, shares);
            }
            else
            {
                if (existing.UserId != task.UserId)
                {
                    Log(db, existing.Id, actorId, ActivityKinds.Assignee,
                        await db.Users.Where(u => u.Id == existing.UserId).Select(u => u.Name).FirstOrDefaultAsync(),
                        await db.Users.Where(u => u.Id == task.UserId).Select(u => u.Name).FirstOrDefaultAsync());
                }
                existing.OwnerId = null;
                existing.Shares.Clear();
                existing.UserId = task.UserId;
                existing.AssociatedUsers = await db.Users.Where(u => associatedUserIds.Contains(u.Id) && u.DeletedAt == null).ToListAsync();
            }
        }

        await db.SaveChangesAsync();

        if (oldParentId is { } oldParent && oldParent != existing.ParentId) await RollUpAndNotifyAsync(db, oldParent, actorId);
        if (existing.ParentId is { } newParent && (statusChanged || newParent != oldParentId)) await RollUpAndNotifyAsync(db, newParent, actorId);

        if (statusChanged && isReviewOrDone)
        {
            var user = existing.UserId == task.UserId ? existing.User : await db.Users.FindAsync(existing.UserId);
            await notifierService.NotifyTaskStatusChangeAsync(existing, user?.Name ?? "Unknown", user, currentUsername);
            await NotifyFilerAsync(db, existing, actorId, movedByPerson: true);
        }

        return TaskSaveResult.Ok(existing.Id);
    }

    public async Task<bool> DeleteTaskAsync(int taskId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks
            .Include(t => t.Shares)
            .Include(t => t.Children)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanDelete(await AccessLoader.LoadAsync(db, actorId))) return false;

        foreach (var child in task.Children)
        {
            child.ParentId = null;
            Log(db, child.Id, actorId, ActivityKinds.Parent, task.Key, null);
        }

        var parentId = task.ParentId;
        db.KanbanTasks.Remove(task);
        await db.SaveChangesAsync();

        if (parentId is { } p) await RollUpAndNotifyAsync(db, p, actorId);
        return true;
    }

    // Walks up the hierarchy, applying StatusRollup at each level, inside the caller's context.
    // Runs as the system: it may update a parent the acting user cannot edit.
    private static async Task<List<KanbanTask>> RollUpAsync(AppDbContext db, int parentId)
    {
        int? currentId = parentId;
        var visited = new HashSet<int>();
        var finished = new List<KanbanTask>();

        while (currentId is { } id && visited.Add(id))
        {
            var parent = await db.KanbanTasks.FirstOrDefaultAsync(t => t.Id == id);
            if (parent is null) return finished;

            var childStatuses = await db.KanbanTasks.Where(t => t.ParentId == id).Select(t => t.Status).ToListAsync();
            var next = StatusRollup.Compute(parent.Type, parent.Status, childStatuses);
            if (next is not { } status) return finished;

            Log(db, parent.Id, null, ActivityKinds.Status, parent.Status.ToString(), status.ToString());
            parent.Status = status;
            parent.StatusSetByRollup = true;
            await db.SaveChangesAsync();
            if (ReportFollowUp.IsFinishStatus(status)) finished.Add(parent);

            currentId = parent.ParentId;
        }
        return finished;
    }

    // A roll-up runs as the system, so a support report that finishes this way is announced to whoever filed it here.
    private async Task RollUpAndNotifyAsync(AppDbContext db, int parentId, int? actorId)
    {
        foreach (var report in await RollUpAsync(db, parentId))
        {
            await NotifyFilerAsync(db, report, actorId, movedByPerson: false);
        }
    }

    private async Task NotifyFilerAsync(AppDbContext db, KanbanTask report, int? actorId, bool movedByPerson)
    {
        if (report.Type != WorkItemType.Support || report.IsPrivate) return;

        var filerId = await db.TaskActivities
            .Where(a => a.TaskId == report.Id && a.Kind == ActivityKinds.Created)
            .Select(a => a.UserId)
            .FirstOrDefaultAsync();
        var associated = await db.KanbanTasks.Where(t => t.Id == report.Id).SelectMany(t => t.AssociatedUsers.Select(u => u.Id)).ToListAsync();
        if (!ReportFollowUp.ShouldNotifyFiler(filerId, actorId, movedByPerson, report.UserId, associated)) return;

        var filer = await db.Users.FirstOrDefaultAsync(u => u.Id == filerId && u.DeletedAt == null);
        if (filer is null || (await AccessLoader.UsersWithAccessAsync(db, report.BoardId, [filer.Id])).Count == 0) return;

        var board = await db.Boards.Where(b => b.Id == report.BoardId).Select(b => b.KeyPrefix).FirstOrDefaultAsync();
        await notifierService.NotifyReportFilerAsync(report, $"{board}-{report.Number}", filer);
    }

    private static async Task<string?> ValidateParentAsync(AppDbContext db, WorkItemType type, int? parentId, int boardId, int? selfId, int actorId, AccessContext access)
    {
        if (parentId is not { } id) return null;
        if (id == selfId) return "An item cannot be its own parent.";

        var expected = StatusRollup.ParentTypesFor(type);
        if (expected.Count == 0) return "Business requirements and support reports cannot have a parent.";

        var parent = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == id);
        if (parent is null || !parent.CanView(access)) return "Parent not found.";
        if (!expected.Contains(parent.Type)) return "The parent must be one level up (Business or Support → Product → Technical).";
        return HierarchyRules.ParentBoardError(boardId, parent.BoardId);
    }

    private static void NormalizeTypeFields(KanbanTask task)
    {
        if (task.Type == WorkItemType.Technical) return;
        task.Discipline = null;
        task.IsBug = false;
    }

    private static async Task<string?> KeyOfAsync(AppDbContext db, int? taskId) =>
        taskId is { } id
            ? await db.KanbanTasks.Where(t => t.Id == id).Select(t => t.Board.KeyPrefix + "-" + t.Number).FirstOrDefaultAsync()
            : null;

    private static string? JoinNames(IEnumerable<string> names)
    {
        var text = string.Join(", ", names.Order());
        return text.Length == 0 ? null : text;
    }

    private static async Task<List<KanbanTask>> ViewableBlockersAsync(AppDbContext db, List<int> ids, int? selfId, int actorId, int boardId)
    {
        var found = await db.KanbanTasks.Include(t => t.Shares).Include(t => t.Board)
            .Where(t => ids.Contains(t.Id) && t.Id != selfId && t.BoardId == boardId).ToListAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        return found.Where(t => t.CanView(access)).ToList();
    }

    // Moving an item moves everything under it: a tree stays on one board. Every moved item gets a new key, loses its
    // sprint (sprints belong to a board), and blocking links that would now cross boards are removed and logged.
    private static async Task<List<KanbanTask>> LoadTreeAsync(AppDbContext db, KanbanTask root)
    {
        var tree = new List<KanbanTask> { root };
        var frontier = new List<int> { root.Id };
        while (frontier.Count > 0)
        {
            var parentIds = frontier;
            var children = await db.KanbanTasks.Include(t => t.AssociatedUsers).Include(t => t.Shares)
                .Where(t => t.ParentId != null && parentIds.Contains(t.ParentId.Value)).ToListAsync();
            tree.AddRange(children);
            frontier = children.Select(c => c.Id).ToList();
        }
        return tree;
    }

    private static async Task MoveTreeAsync(AppDbContext db, List<KanbanTask> tree, Board board, int actorId)
    {
        var prefixes = await db.Boards.ToDictionaryAsync(b => b.Id, b => b.KeyPrefix);
        foreach (var item in tree)
        {
            var oldKey = $"{prefixes[item.BoardId]}-{item.Number}";
            if (item.SprintId is not null)
            {
                Log(db, item.Id, actorId, ActivityKinds.Sprint, await SprintNameAsync(db, item.SprintId), null);
                item.SprintId = null;
            }
            item.BoardId = board.Id;
            item.Number = board.NextNumber++;
            Log(db, item.Id, actorId, ActivityKinds.Board, oldKey, $"{board.KeyPrefix}-{item.Number}");
        }

        db.ChangeTracker.DetectChanges();
        var ids = tree.Select(t => t.Id).ToList();
        var linked = await db.KanbanTasks.Include(t => t.BlockedBy).ThenInclude(b => b.Board)
            .Where(t => ids.Contains(t.Id) || t.BlockedBy.Any(b => ids.Contains(b.Id))).ToListAsync();
        foreach (var item in linked)
        {
            var crossing = item.BlockedBy.Where(b => !HierarchyRules.SameBoard(item.BoardId, b.BoardId)).ToList();
            if (crossing.Count == 0) continue;
            Log(db, item.Id, actorId, ActivityKinds.BlockedBy, JoinNames(item.BlockedBy.Select(b => b.Key)), JoinNames(item.BlockedBy.Except(crossing).Select(b => b.Key)));
            foreach (var gone in crossing) item.BlockedBy.Remove(gone);
        }
    }

    // Walks the blockers' own blockers; reaching the item itself means a cycle.
    private static async Task<bool> WouldCycleAsync(AppDbContext db, int itemId, List<int> blockerIds)
    {
        var links = await db.KanbanTasks.Where(t => t.BlockedBy.Any())
            .Select(t => new { t.Id, Blockers = t.BlockedBy.Select(b => b.Id).ToList() })
            .ToDictionaryAsync(x => x.Id, x => x.Blockers);
        var seen = new HashSet<int>();
        var queue = new Queue<int>(blockerIds);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (id == itemId) return true;
            if (!seen.Add(id) || !links.TryGetValue(id, out var next)) continue;
            foreach (var n in next) queue.Enqueue(n);
        }
        return false;
    }

    public async Task<List<Label>> GetLabelsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Labels.OrderBy(l => l.Name).ToListAsync();
    }

    public async Task<string?> SaveLabelAsync(Label label, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!RoleAccess.Can((await AccessLoader.LoadAsync(db, actorId)).Role, Permission.ManageBoards)) return "You can't change labels.";

        var name = label.Name.Trim();
        if (name.Length == 0) return "Give the label a name.";
        if (name.Length > 40) return "Keep label names under 40 characters.";
        if (!LabelColors.All.Contains(label.Color)) label.Color = LabelColors.All[0];

        if (await db.Labels.AnyAsync(l => l.Id != label.Id && l.Name.ToLower() == name.ToLower()))
        {
            return "A label with that name already exists.";
        }
        if (label.Id == 0)
        {
            db.Labels.Add(new Label { Name = name, Color = label.Color });
        }
        else
        {
            var existing = await db.Labels.FindAsync(label.Id);
            if (existing is null) return "Label not found.";
            existing.Name = name;
            existing.Color = label.Color;
        }
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<bool> DeleteLabelAsync(int id, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!RoleAccess.Can((await AccessLoader.LoadAsync(db, actorId)).Role, Permission.ManageBoards)) return false;
        return await db.Labels.Where(l => l.Id == id).ExecuteDeleteAsync() > 0;
    }

    private static void Log(AppDbContext db, int taskId, int? userId, string kind, string? oldValue, string? newValue) =>
        db.TaskActivities.Add(new TaskActivity { TaskId = taskId, UserId = userId, Kind = kind, OldValue = oldValue, NewValue = newValue });

    public const int MaxCommentLength = 10_000;

    public async Task<List<TaskComment>> GetCommentsAsync(int taskId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(await AccessLoader.LoadAsync(db, viewerId))) return [];

        return await db.TaskComments
            .Include(c => c.User)
            .Where(c => c.TaskId == taskId)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync();
    }

    // Anyone who can see an item may discuss it, including read-only sharees; only the author edits or deletes.
    public async Task<List<TriageItem>> GetTriageQueueAsync(int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        if (!RoleAccess.Can(access.Role, Permission.TriageSupport) || !RoleAccess.Can(access.Role, ItemAction.View, WorkItemType.Support)) return [];

        var reports = await db.KanbanTasks
            .Include(t => t.Board)
            .Include(t => t.Shares)
            .OnVisibleBoards(access)
            .Where(t => t.Type == WorkItemType.Support && !t.Children.Any() && !t.Board.IsArchived)
            .Where(t => !t.IsPrivate || t.OwnerId == viewerId || t.Shares.Any(s => s.UserId == viewerId))
            .ToListAsync();
        reports = reports.Where(t => TriageRules.NeedsTriage(t.Type, t.Status, 0)).ToList();

        var ids = reports.Select(t => t.Id).ToList();
        var created = await db.TaskActivities.Include(a => a.User)
            .Where(a => ids.Contains(a.TaskId) && a.Kind == ActivityKinds.Created)
            .ToListAsync();
        var files = await db.Attachments.Where(a => ids.Contains(a.TaskId)).GroupBy(a => a.TaskId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);

        var items = reports.Select(t =>
        {
            var c = created.FirstOrDefault(a => a.TaskId == t.Id);
            return new TriageItem(t, c?.CreatedAt ?? DateTime.UtcNow, c?.User?.Name, files.GetValueOrDefault(t.Id));
        });
        return TriageRules.Order(items, i => i.Report.Priority, i => i.CreatedAt).ToList();
    }

    // Open and finished support reports the viewer may see, summarised for the dashboard. Time to done runs from the
    // report's Created entry to the last time it moved to Done, so a reopened report counts as open again.
    public async Task<SupportDashboard> GetSupportDashboardAsync(int viewerId, int weeks)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        weeks = SupportMetrics.ClampWeeks(weeks);
        if (!RoleAccess.Can(access.Role, Permission.ViewSupportDashboard) || !RoleAccess.Can(access.Role, ItemAction.View, WorkItemType.Support))
            return new SupportDashboard(SupportMetrics.Build([], DateTime.UtcNow, weeks), []);

        var reports = await db.KanbanTasks
            .Include(t => t.Board)
            .Include(t => t.Shares)
            .OnVisibleBoards(access)
            .Where(t => t.Type == WorkItemType.Support && !t.Board.IsArchived)
            .Where(t => !t.IsPrivate || t.OwnerId == viewerId || t.Shares.Any(s => s.UserId == viewerId))
            .ToListAsync();

        var ids = reports.Select(t => t.Id).ToList();
        var entries = await db.TaskActivities
            .Where(a => ids.Contains(a.TaskId) && (a.Kind == ActivityKinds.Created || (a.Kind == ActivityKinds.Status && a.NewValue == nameof(KanbanTaskStatus.Done))))
            .Select(a => new { a.TaskId, a.Kind, a.CreatedAt })
            .ToListAsync();
        var created = entries.Where(a => a.Kind == ActivityKinds.Created).GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.Min(a => a.CreatedAt));
        var done = entries.Where(a => a.Kind == ActivityKinds.Status).GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.Max(a => a.CreatedAt));

        var now = DateTime.UtcNow;
        var rows = reports.Select(t =>
        {
            var start = created.GetValueOrDefault(t.Id, now);
            DateTime? finish = t.Status == KanbanTaskStatus.Done ? done.GetValueOrDefault(t.Id, start) : null;
            return new SupportRow(t.Id, t.Key, t.Title, t.Priority, t.Status, start, finish);
        }).ToList();

        var summary = SupportMetrics.Build(rows, now, weeks);
        var shown = summary.Oldest.Select(r => r.Id).ToHashSet();
        return new SupportDashboard(summary, reports.Where(t => shown.Contains(t.Id)).ToList());
    }

    // Items that reached Done between the two dates (inclusive, the viewer's local days), for release notes. The date an
    // item finished is the last time it moved to Done. Private items never appear: the notes are meant to be shared.
    public async Task<List<ReleaseEntry>> GetFinishedItemsAsync(int viewerId, int? boardId, DateTime from, DateTime to)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        if (!RoleAccess.Can(access.Role, Permission.ViewReleaseNotes)) return [];

        var types = new[] { WorkItemType.Product, WorkItemType.Technical }.Where(t => RoleAccess.Can(access.Role, ItemAction.View, t)).ToList();
        var startUtc = DateTime.SpecifyKind(from.Date, DateTimeKind.Local).ToUniversalTime();
        var endUtc = DateTime.SpecifyKind(to.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();

        var items = await db.KanbanTasks
            .Include(t => t.Board)
            .OnVisibleBoards(access)
            .Where(t => t.Status == KanbanTaskStatus.Done && !t.IsPrivate && !t.Board.IsArchived && types.Contains(t.Type))
            .Where(t => boardId == null || t.BoardId == boardId)
            .ToListAsync();

        var ids = items.Select(t => t.Id).ToList();
        var entries = await db.TaskActivities
            .Where(a => ids.Contains(a.TaskId) && (a.Kind == ActivityKinds.Created || (a.Kind == ActivityKinds.Status && a.NewValue == nameof(KanbanTaskStatus.Done))))
            .Select(a => new { a.TaskId, a.Kind, a.CreatedAt })
            .ToListAsync();
        var created = entries.Where(a => a.Kind == ActivityKinds.Created).GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.Min(a => a.CreatedAt));
        var done = entries.Where(a => a.Kind == ActivityKinds.Status).GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.Max(a => a.CreatedAt));

        return items
            .Select(t => (Task: t, At: done.TryGetValue(t.Id, out var d) ? d : created.GetValueOrDefault(t.Id)))
            .Where(x => x.At >= startUtc && x.At < endUtc)
            .Select(x => new ReleaseEntry(x.Task.Id, x.Task.Key, x.Task.Title, x.Task.Type, x.Task.IsBug, x.At))
            .ToList();
    }

    // Creates a product item under the report with the report's text as its problem. The roll-up and the
    // normal create checks do the rest, so the report leaves the queue as soon as it has a child.
    public async Task<TaskSaveResult> TurnIntoProductItemAsync(int reportId, string title, int actorId)
    {
        title = title.Trim();
        if (title.Length == 0) return TaskSaveResult.Fail("Enter a title.");

        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var report = await db.KanbanTasks.Include(t => t.Board).Include(t => t.Shares).Include(t => t.Children)
            .FirstOrDefaultAsync(t => t.Id == reportId);
        if (!RoleAccess.Can(access.Role, Permission.TriageSupport) || report is null || report.Type != WorkItemType.Support || !report.CanView(access))
            return TaskSaveResult.Fail("Task not found.");

        var product = new KanbanTask
        {
            Title = title,
            Description = TriageRules.ProductDescription(report.Key, report.Description),
            Type = WorkItemType.Product,
            Status = BoardLists.StartFor(WorkItemType.Product),
            ParentId = report.Id,
            BoardId = report.BoardId,
            Priority = report.Priority,
            UserId = actorId
        };
        return await CreateTaskAsync(product, [], [], [], actorId);
    }

    // Closing a report without work needs a reason, which is kept as a comment on the report.
    public async Task<TaskSaveResult> CloseReportAsync(int reportId, string reason, int actorId, string? currentUsername = null)
    {
        reason = reason.Trim();
        if (reason.Length == 0) return TaskSaveResult.Fail("Say why you are closing it.");

        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var report = await db.KanbanTasks.Include(t => t.Board).Include(t => t.Shares).Include(t => t.Children)
            .Include(t => t.User).Include(t => t.AssociatedUsers)
            .FirstOrDefaultAsync(t => t.Id == reportId);
        if (!RoleAccess.Can(access.Role, Permission.TriageSupport) || report is null || report.Type != WorkItemType.Support || !report.CanEdit(access))
            return TaskSaveResult.Fail("Task not found.");
        if (!TriageRules.NeedsTriage(report.Type, report.Status, report.Children.Count))
            return TaskSaveResult.Fail("Only a report nobody has started on can be closed here.");

        db.TaskComments.Add(new TaskComment { TaskId = report.Id, UserId = actorId, Body = reason.Length > MaxCommentLength ? reason[..MaxCommentLength] : reason });
        Log(db, report.Id, actorId, ActivityKinds.Comment, null, Excerpt(reason));
        Log(db, report.Id, actorId, ActivityKinds.Status, report.Status.ToString(), KanbanTaskStatus.Done.ToString());
        report.Status = KanbanTaskStatus.Done;
        report.StatusSetByRollup = false;
        await db.SaveChangesAsync();

        await notifierService.NotifyTaskStatusChangeAsync(report, report.User?.Name ?? "Unknown", report.User, currentUsername);
        await NotifyFilerAsync(db, report, actorId, movedByPerson: true);
        return TaskSaveResult.Ok(report.Id);
    }

    public async Task<TaskSaveResult> AddCommentAsync(int taskId, string body, int actorId)
    {
        body = body.Trim();
        if (body.Length == 0) return TaskSaveResult.Fail("Write a comment first.");
        if (body.Length > MaxCommentLength) return TaskSaveResult.Fail("The comment is too long.");

        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanView(await AccessLoader.LoadAsync(db, actorId))) return TaskSaveResult.Fail("Task not found.");

        var comment = new TaskComment { TaskId = taskId, UserId = actorId, Body = body };
        db.TaskComments.Add(comment);
        Log(db, taskId, actorId, ActivityKinds.Comment, null, Excerpt(body));
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(comment.Id);
    }

    public async Task<TaskSaveResult> UpdateCommentAsync(int commentId, string body, int actorId)
    {
        body = body.Trim();
        if (body.Length == 0) return TaskSaveResult.Fail("Write a comment first.");
        if (body.Length > MaxCommentLength) return TaskSaveResult.Fail("The comment is too long.");

        await using var db = await factory.CreateDbContextAsync();
        var comment = await db.TaskComments.FirstOrDefaultAsync(c => c.Id == commentId);
        if (comment is null || comment.UserId != actorId) return TaskSaveResult.Fail("Only the author can change a comment.");

        comment.Body = body;
        comment.EditedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(comment.Id);
    }

    public async Task<bool> DeleteCommentAsync(int commentId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.TaskComments.Where(c => c.Id == commentId && c.UserId == actorId).ExecuteDeleteAsync() > 0;
    }

    private static string Excerpt(string text)
    {
        var plain = MarkdownHelper.ToPlainText(text).ReplaceLineEndings(" ");
        return plain.Length <= 80 ? plain : plain[..80] + "…";
    }

    // The page loads twice (prerender, then the live circuit), so only the live load marks the visit as seen, and a
    // reload keeps the same "since" so the changes list doesn't empty itself.
    public async Task<MyWorkData> GetMyWorkAsync(int userId, bool markSeen = true, DateTime? since = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var me = await db.Users.FirstAsync(u => u.Id == userId);
        var access = await AccessLoader.LoadAsync(db, userId);
        var memberBoards = access.MemberBoardIds.ToList();
        var viewableTypes = RoleAccess.TypesFor(me.Role, ItemAction.View);
        since ??= me.LastSeenMyWorkAt ?? DateTime.UtcNow.AddDays(-7);

        var visible = db.KanbanTasks
            .Include(t => t.Board)
            .Include(t => t.Children).ThenInclude(c => c.Shares)
            .AsSplitQuery()
            .OnVisibleBoards(access)
            .Where(t => viewableTypes.Contains(t.Type))
            .Where(t => !t.IsPrivate || t.OwnerId == userId || t.Shares.Any(s => s.UserId == userId));

        var recentlyDone = DateTime.UtcNow.AddDays(-7);
        var mine = await visible
            .Where(t => t.UserId == userId || (t.IsPrivate && t.OwnerId == userId) || t.AssociatedUsers.Any(u => u.Id == userId)
                || (t.Type == WorkItemType.Support && t.Activities.Any(a => a.Kind == ActivityKinds.Created && a.UserId == userId)))
            .Where(t => t.Status != KanbanTaskStatus.Done || t.Activities.Any(a => a.CreatedAt >= recentlyDone))
            .OrderBy(t => t.DisplayOrder)
            .ToListAsync();

        var mention = "@" + me.Username;
        var mentionComments = await db.TaskComments
            .Include(c => c.User)
            .Include(c => c.Task!).ThenInclude(t => t.Board)
            .Where(c => c.UserId != userId && c.Body.Contains(mention) && c.CreatedAt >= DateTime.UtcNow.AddDays(-30))
            .Where(c => viewableTypes.Contains(c.Task!.Type))
            .Where(c => access.IsAdmin || memberBoards.Contains(c.Task!.BoardId))
            .Where(c => !c.Task!.IsPrivate || c.Task.OwnerId == userId || c.Task.Shares.Any(s => s.UserId == userId))
            .OrderByDescending(c => c.CreatedAt)
            .Take(50)
            .ToListAsync();
        // SQL Contains also matches "@ann" inside "@anna"; the helper checks the whole name.
        mentionComments = mentionComments.Where(c => Mentions.IsMentioned(c.Body, me.Username)).Take(10).ToList();

        var myIds = mine.Select(t => t.Id).ToList();
        var changes = await db.TaskActivities
            .Include(a => a.User)
            .Include(a => a.Task!).ThenInclude(t => t.Board)
            .Where(a => myIds.Contains(a.TaskId) && a.CreatedAt > since && a.UserId != userId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(15)
            .ToListAsync();

        var activeSprints = RoleAccess.Can(me.Role, Permission.ViewSprints)
            ? await db.Sprints
                .Include(x => x.Board)
                .Include(x => x.Tasks)
                .OnVisibleBoards(access)
                .Where(x => x.State == SprintState.Active && !x.Board.IsArchived)
                .OrderBy(x => x.Board.Name)
                .ToListAsync()
            : [];

        if (markSeen)
        {
            me.LastSeenMyWorkAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        return new MyWorkData(me, mine, mentionComments, changes, since.Value, activeSprints);
    }

    public async Task<bool> NeedsTourAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.AnyAsync(u => u.Id == userId && !u.HasSeenTour);
    }

    public async Task MarkTourSeenAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u.SetProperty(x => x.HasSeenTour, true));
    }

    private static async Task<string?> ValidateSprintFieldsAsync(AppDbContext db, KanbanTask task, bool hasChildren)
    {
        if (!SprintRules.IsValidEstimate(task.Estimate)) return "Estimates use 1, 2, 3, 5 or 8 points.";
        if (task.SprintId is not { } sprintId) return null;
        if (!SprintRules.CanBeInSprint(task.Type, hasChildren)) return "Only technical tasks and product items without children go into a sprint.";

        var sprint = await db.Sprints.FirstOrDefaultAsync(x => x.Id == sprintId);
        if (sprint is null || sprint.BoardId != task.BoardId) return "Sprint not found.";
        return sprint.State == SprintState.Closed ? "This sprint is closed." : null;
    }

    private static async Task<string?> SprintNameAsync(AppDbContext db, int? sprintId) =>
        sprintId is null ? null : await db.Sprints.Where(x => x.Id == sprintId).Select(x => x.Name).FirstOrDefaultAsync();

    public async Task<List<Sprint>> GetSprintsAsync(int boardId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!(await AccessLoader.LoadAsync(db, viewerId)).CanSee(boardId)) return [];
        return await db.Sprints
            .Include(x => x.Tasks)
            .Where(x => x.BoardId == boardId)
            .OrderBy(x => x.State == SprintState.Active ? 0 : x.State == SprintState.Planned ? 1 : 2)
            .ThenByDescending(x => x.State == SprintState.Closed ? x.StartDate : DateTime.MinValue)
            .ThenBy(x => x.StartDate)
            .ToListAsync();
    }

    public async Task<List<Sprint>> GetOpenSprintsAsync(int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        return await db.Sprints.OnVisibleBoards(access).Where(x => x.State != SprintState.Closed).OrderBy(x => x.StartDate).ToListAsync();
    }

    public async Task<Sprint?> GetActiveSprintAsync(int boardId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!(await AccessLoader.LoadAsync(db, viewerId)).CanSee(boardId)) return null;
        return await db.Sprints.Include(x => x.Tasks).FirstOrDefaultAsync(x => x.BoardId == boardId && x.State == SprintState.Active);
    }

    public async Task<(string Name, DateTime Start, DateTime End)> SuggestSprintAsync(int boardId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var count = await db.Sprints.CountAsync(x => x.BoardId == boardId);
        var latestEnd = await db.Sprints.Where(x => x.BoardId == boardId && x.State != SprintState.Closed)
            .OrderByDescending(x => x.EndDate).Select(x => (DateTime?)x.EndDate).FirstOrDefaultAsync();
        var (start, end) = SprintRules.DefaultDates(DateTime.Today, latestEnd);
        return (SprintRules.DefaultName(count), start, end);
    }

    public async Task<TaskSaveResult> SaveSprintAsync(Sprint sprint, int actorId)
    {
        sprint.Name = sprint.Name.Trim();
        sprint.Goal = sprint.Goal.Trim();
        if (sprint.Name.Length == 0) return TaskSaveResult.Fail("Give the sprint a name.");
        if (SprintRules.ValidateDates(sprint.StartDate, sprint.EndDate) is { } dateError) return TaskSaveResult.Fail(dateError);

        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        if (sprint.Id == 0)
        {
            if (!access.CanSee(sprint.BoardId) || !await db.Boards.AnyAsync(b => b.Id == sprint.BoardId && !b.IsArchived)) return TaskSaveResult.Fail("Board not found.");
            if (!CanPlanSprints(access, sprint.BoardId)) return TaskSaveResult.Fail(NoSprintRights);
            var created = new Sprint
            {
                BoardId = sprint.BoardId, Name = sprint.Name, Goal = sprint.Goal,
                StartDate = sprint.StartDate.Date, EndDate = sprint.EndDate.Date, State = SprintState.Planned
            };
            db.Sprints.Add(created);
            await db.SaveChangesAsync();
            return TaskSaveResult.Ok(created.Id);
        }

        var existing = await db.Sprints.FirstOrDefaultAsync(x => x.Id == sprint.Id);
        if (existing is null || !access.CanSee(existing.BoardId)) return TaskSaveResult.Fail("Sprint not found.");
        if (!CanPlanSprints(access, existing.BoardId)) return TaskSaveResult.Fail(NoSprintRights);
        if (existing.State == SprintState.Closed) return TaskSaveResult.Fail("This sprint is closed.");
        existing.Name = sprint.Name;
        existing.Goal = sprint.Goal;
        existing.StartDate = sprint.StartDate.Date;
        existing.EndDate = sprint.EndDate.Date;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(existing.Id);
    }

    // Moves a planned item in or out of a sprint; used by the planning page.
    public async Task<TaskSaveResult> SetTaskSprintAsync(int taskId, int? sprintId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).Include(t => t.Children).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanEdit(await AccessLoader.LoadAsync(db, actorId))) return TaskSaveResult.Fail("You cannot edit this task.");
        if (task.SprintId == sprintId) return TaskSaveResult.Ok(task.Id);

        var probe = new KanbanTask { Type = task.Type, BoardId = task.BoardId, SprintId = sprintId, Estimate = task.Estimate };
        if (await ValidateSprintFieldsAsync(db, probe, task.Children.Count > 0) is { } error) return TaskSaveResult.Fail(error);

        Log(db, task.Id, actorId, ActivityKinds.Sprint, await SprintNameAsync(db, task.SprintId), await SprintNameAsync(db, sprintId));
        task.SprintId = sprintId;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(task.Id);
    }

    public async Task<TaskSaveResult> SetTaskEstimateAsync(int taskId, int? estimate, int actorId)
    {
        if (estimate is not null && !SprintRules.IsValidEstimate(estimate)) return TaskSaveResult.Fail("Estimates use 1, 2, 3, 5 or 8 points.");
        await using var db = await factory.CreateDbContextAsync();
        var task = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || !task.CanEdit(await AccessLoader.LoadAsync(db, actorId))) return TaskSaveResult.Fail("You cannot edit this task.");
        if (task.Estimate == estimate) return TaskSaveResult.Ok(task.Id);

        Log(db, task.Id, actorId, ActivityKinds.Estimate, task.Estimate?.ToString(), estimate?.ToString());
        task.Estimate = estimate;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(task.Id);
    }

    public async Task<TaskSaveResult> StartSprintAsync(int sprintId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var sprint = await db.Sprints.Include(x => x.Tasks).FirstOrDefaultAsync(x => x.Id == sprintId);
        if (sprint is null || !access.CanSee(sprint.BoardId)) return TaskSaveResult.Fail("Sprint not found.");
        if (!CanPlanSprints(access, sprint.BoardId)) return TaskSaveResult.Fail(NoSprintRights);
        if (sprint.State != SprintState.Planned) return TaskSaveResult.Fail("Only a planned sprint can start.");
        if (await db.Sprints.AnyAsync(x => x.BoardId == sprint.BoardId && x.State == SprintState.Active))
        {
            return TaskSaveResult.Fail("Close the active sprint before starting another.");
        }

        sprint.State = SprintState.Active;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(sprint.Id);
    }

    // Unfinished items go to the chosen planned sprint, or back to the backlog when none is chosen.
    public async Task<TaskSaveResult> CloseSprintAsync(int sprintId, int? moveToSprintId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var sprint = await db.Sprints.Include(x => x.Tasks).FirstOrDefaultAsync(x => x.Id == sprintId);
        if (sprint is null || !access.CanSee(sprint.BoardId)) return TaskSaveResult.Fail("Sprint not found.");
        if (!CanPlanSprints(access, sprint.BoardId)) return TaskSaveResult.Fail(NoSprintRights);
        if (sprint.State != SprintState.Active) return TaskSaveResult.Fail("Only the active sprint can be closed.");

        Sprint? target = null;
        if (moveToSprintId is { } targetId)
        {
            target = await db.Sprints.FirstOrDefaultAsync(x => x.Id == targetId);
            if (target is null || target.BoardId != sprint.BoardId || target.State != SprintState.Planned)
            {
                return TaskSaveResult.Fail("Pick a planned sprint on the same board.");
            }
        }

        // Committed = everything in the sprint at its end, including items added after it started.
        sprint.CommittedPoints = SprintRules.SumPoints(sprint.Tasks);
        sprint.FinishedPoints = SprintRules.FinishedPoints(sprint.Tasks);
        sprint.ScopeItemIds = string.Join(',', sprint.Tasks.Select(t => t.Id));

        foreach (var task in sprint.Tasks.Where(t => t.Status != KanbanTaskStatus.Done).ToList())
        {
            Log(db, task.Id, actorId, ActivityKinds.Sprint, sprint.Name, target?.Name);
            task.SprintId = target?.Id;
        }

        sprint.State = SprintState.Closed;
        sprint.ClosedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(sprint.Id);
    }

    public async Task<SprintReport?> GetSprintReportAsync(int sprintId, int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        if (!RoleAccess.Can(access.Role, Permission.ViewSprints)) return null;
        var sprint = await db.Sprints.Include(x => x.Board).Include(x => x.Tasks).FirstOrDefaultAsync(x => x.Id == sprintId);
        if (sprint is null || !access.CanSee(sprint.BoardId)) return null;

        // A closed sprint's items may have moved on; its stored scope still names them.
        var ids = sprint.State == SprintState.Closed && sprint.ScopeItemIds.Length > 0
            ? SprintRules.ParseIds(sprint.ScopeItemIds)
            : sprint.Tasks.Select(t => t.Id).ToList();

        var items = await db.KanbanTasks.Include(t => t.Board).Include(t => t.Shares).Include(t => t.Sprint).Include(t => t.User)
            .Where(t => ids.Contains(t.Id)).ToListAsync();
        var statusLog = await db.TaskActivities
            .Where(a => ids.Contains(a.TaskId) && a.Kind == ActivityKinds.Status)
            .OrderBy(a => a.CreatedAt).ToListAsync();

        var cutoff = sprint.ClosedAt ?? DateTime.UtcNow;
        var rows = new List<SprintReportItem>();
        var burn = new List<BurndownItem>();
        foreach (var item in items)
        {
            var log = statusLog.Where(a => a.TaskId == item.Id).ToList();
            var beforeStart = log.LastOrDefault(a => a.CreatedAt.ToLocalTime().Date < sprint.StartDate.Date);
            // Without an earlier change the item's first logged old value (or its current status) is where it began.
            var startStatus = beforeStart?.NewValue ?? log.FirstOrDefault()?.OldValue ?? item.Status.ToString();
            var changes = log.Where(a => a.CreatedAt <= cutoff && a.CreatedAt.ToLocalTime().Date >= sprint.StartDate.Date)
                .Select(a => (a.CreatedAt.ToLocalTime().Date, a.NewValue == nameof(KanbanTaskStatus.Done))).ToList();
            var finished = sprint.State == SprintState.Closed
                ? (changes.Count > 0 ? changes[^1].Item2 : startStatus == nameof(KanbanTaskStatus.Done))
                : item.Status == KanbanTaskStatus.Done;

            burn.Add(new BurndownItem(item.Estimate, startStatus == nameof(KanbanTaskStatus.Done), changes));
            rows.Add(new SprintReportItem(item, item.CanView(access), finished));
        }

        // The chart keeps the planned dates; the actual line stops when the sprint closed (or today).
        var actualUntil = sprint.ClosedAt?.ToLocalTime().Date ?? DateTime.Today;
        var burndown = SprintRules.BuildBurndown(sprint.StartDate, sprint.EndDate, actualUntil, burn);
        return new SprintReport(sprint, rows.OrderBy(r => r.Finished).ThenBy(r => r.Item.Number).ToList(), burndown);
    }

    public async Task<TaskSaveResult> DeleteSprintAsync(int sprintId, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        var sprint = await db.Sprints.FirstOrDefaultAsync(x => x.Id == sprintId);
        if (sprint is null || !access.CanSee(sprint.BoardId)) return TaskSaveResult.Fail("Sprint not found.");
        if (!CanPlanSprints(access, sprint.BoardId)) return TaskSaveResult.Fail(NoSprintRights);
        if (sprint.State != SprintState.Planned) return TaskSaveResult.Fail("Only a planned sprint can be deleted.");
        await db.KanbanTasks.Where(t => t.SprintId == sprintId).ExecuteUpdateAsync(u => u.SetProperty(t => t.SprintId, (int?)null));
        db.Sprints.Remove(sprint);
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(sprintId);
    }

    public async Task<string?> GetGitLabSecretAsync(int boardId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Boards.Where(b => b.Id == boardId).Select(b => b.GitLabSecret).FirstOrDefaultAsync();
    }

    public async Task<bool> SetGitLabSecretAsync(int boardId, string encryptedSecret, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!(await AccessLoader.LoadAsync(db, actorId)).CanManageBoard(boardId)) return false;
        return await db.Boards.Where(b => b.Id == boardId).ExecuteUpdateAsync(u => u.SetProperty(b => b.GitLabSecret, encryptedSecret)) > 0;
    }

    // Applies one webhook delivery. GitLab may send the same event twice, so every step is idempotent:
    // links are upserted by URL and statuses only move forward.
    public async Task<int> ApplyGitLabEventAsync(GitLabEvent ev)
    {
        await using var db = await factory.CreateDbContextAsync();

        if (ev.Kind == GitLabEventKind.Pipeline)
        {
            var links = await db.MergeRequestLinks
                .Where(m => (ev.Url != "" && m.Url == ev.Url) || (ev.SourceBranch != "" && m.SourceBranch == ev.SourceBranch && m.State == "opened"))
                .ToListAsync();
            foreach (var link in links)
            {
                link.PipelineStatus = ev.PipelineStatus;
                link.UpdatedAt = DateTime.UtcNow;
            }
            await db.SaveChangesAsync();
            return links.Count;
        }

        if (ev.Url.Length == 0) return 0;
        var boards = await db.Boards.Where(b => !b.IsArchived).ToListAsync();
        var keys = GitLabEvents.FindKeys(ev.SearchText, boards.Select(b => b.KeyPrefix));
        var touched = 0;
        foreach (var (prefix, number) in keys)
        {
            var board = boards.First(b => b.KeyPrefix.Equals(prefix, StringComparison.OrdinalIgnoreCase));
            var task = await db.KanbanTasks.Include(t => t.MergeRequests).FirstOrDefaultAsync(t => t.BoardId == board.Id && t.Number == number);
            if (task is null) continue;
            touched++;

            var link = task.MergeRequests.FirstOrDefault(m => m.Url == ev.Url);
            if (link is null)
            {
                link = new MergeRequestLink { Url = ev.Url };
                task.MergeRequests.Add(link);
                Log(db, task.Id, null, ActivityKinds.MergeRequest, null, ev.Title);
            }
            link.Title = ev.Title.Length > 0 ? ev.Title : link.Title;
            link.SourceBranch = ev.SourceBranch;
            link.State = ev.State is "merged" or "closed" ? ev.State : "opened";
            link.UpdatedAt = DateTime.UtcNow;

            // Parents follow through roll-up; only items without children move directly.
            var hasChildren = await db.KanbanTasks.AnyAsync(t => t.ParentId == task.Id);
            if (!hasChildren && GitLabEvents.TargetStatus(ev, task.Status) is { } target)
            {
                Log(db, task.Id, null, ActivityKinds.Status, task.Status.ToString(), target.ToString());
                task.Status = target;
                task.StatusSetByRollup = false;
            }
        }
        await db.SaveChangesAsync();

        foreach (var (prefix, number) in keys)
        {
            var parentId = await db.KanbanTasks
                .Where(t => t.Board.KeyPrefix == prefix && t.Number == number).Select(t => t.ParentId).FirstOrDefaultAsync();
            if (parentId is { } id) await RollUpAndNotifyAsync(db, id, null);
        }
        return touched;
    }

    public async Task<KanbanTask?> FindByKeyAsync(string key, int viewerId)
    {
        var dash = key.LastIndexOf('-');
        if (dash <= 0 || !int.TryParse(key[(dash + 1)..], out var number)) return null;
        var prefix = key[..dash].ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        var found = await db.KanbanTasks.Include(t => t.Shares).FirstOrDefaultAsync(t => t.Board.KeyPrefix == prefix && t.Number == number);
        return found is not null && found.CanView(access) ? found : null;
    }

    public async Task<bool> SaveWipLimitsAsync(int boardId, Dictionary<KanbanTaskStatus, int> limits, int actorId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!(await AccessLoader.LoadAsync(db, actorId)).CanManageBoard(boardId)) return false;
        var text = SprintRules.FormatWipLimits(limits);
        return await db.Boards.Where(b => b.Id == boardId).ExecuteUpdateAsync(u => u.SetProperty(b => b.WipLimits, text)) > 0;
    }

    public async Task<List<Board>> GetBoardsAsync(int viewerId, bool includeArchived = false, bool withMembers = false)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        IQueryable<Board> boards = db.Boards;
        if (withMembers) boards = db.Boards.Include(b => b.Members.Where(m => m.User.DeletedAt == null && m.User.Role != UserRole.Admin));
        return await boards
            .OnVisibleBoards(access)
            .Where(b => includeArchived || !b.IsArchived)
            .OrderBy(b => b.Name)
            .ToListAsync();
    }

    // A new board needs the CreateBoards role permission and makes its creator the Manager; changing one needs to be its Manager.
    public async Task<TaskSaveResult> SaveBoardAsync(Board board, int actorId)
    {
        board.Name = board.Name.Trim();
        board.KeyPrefix = board.KeyPrefix.Trim().ToUpperInvariant();

        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, actorId);
        if (board.Id == 0 ? !access.CanCreateBoards : !access.CanManageBoard(board.Id)) return TaskSaveResult.Fail("You can't manage this board.");

        if (string.IsNullOrEmpty(board.Name)) return TaskSaveResult.Fail("Name is required.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(board.KeyPrefix, "^[A-Z][A-Z0-9]{1,5}$"))
        {
            return TaskSaveResult.Fail("Key prefix must be 2 to 6 letters or digits, starting with a letter.");
        }
        if (!Enum.IsDefined(board.DefaultLevel)) return TaskSaveResult.Fail("Choose a valid option.");
        if (await db.Boards.AnyAsync(b => b.KeyPrefix == board.KeyPrefix && b.Id != board.Id))
        {
            return TaskSaveResult.Fail("Another board already uses this key prefix.");
        }

        if (board.Id == 0)
        {
            var created = new Board
            {
                Name = board.Name, KeyPrefix = board.KeyPrefix, Description = board.Description.Trim(),
                DefaultLevel = board.DefaultLevel, AutoJoinNewUsers = board.AutoJoinNewUsers
            };
            created.Members.Add(new BoardMember { UserId = actorId, Level = BoardLevel.Manager });
            db.Boards.Add(created);
            await db.SaveChangesAsync();
            return TaskSaveResult.Ok(created.Id);
        }

        var existing = await db.Boards.FirstOrDefaultAsync(b => b.Id == board.Id);
        if (existing is null) return TaskSaveResult.Fail("Board not found.");
        existing.Name = board.Name;
        existing.KeyPrefix = board.KeyPrefix;
        existing.Description = board.Description.Trim();
        existing.IsArchived = board.IsArchived;
        existing.DefaultLevel = board.DefaultLevel;
        existing.AutoJoinNewUsers = board.AutoJoinNewUsers;
        await db.SaveChangesAsync();
        return TaskSaveResult.Ok(existing.Id);
    }

    private static async Task<List<TaskShare>> BuildSharesAsync(AppDbContext db, List<TaskShare> requested, int ownerId)
    {
        var ids = requested.Select(r => r.UserId).Where(id => id != ownerId).Distinct().ToList();
        var validIds = await db.Users.Where(u => ids.Contains(u.Id) && u.DeletedAt == null).Select(u => u.Id).ToListAsync();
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

    // Who can be put on an item of each board the viewer can see: its members and the admins. The panel's pickers use it.
    public async Task<Dictionary<int, HashSet<int>>> GetBoardPeopleAsync(int viewerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var access = await AccessLoader.LoadAsync(db, viewerId);
        var boardIds = await db.Boards.OnVisibleBoards(access).Select(b => b.Id).ToListAsync();
        var admins = await db.Users.Where(u => u.Role == UserRole.Admin && u.DeletedAt == null).Select(u => u.Id).ToListAsync();
        var members = await db.BoardMembers.Where(m => boardIds.Contains(m.BoardId)).Select(m => new { m.BoardId, m.UserId }).ToListAsync();
        return boardIds.ToDictionary(id => id, id => members.Where(m => m.BoardId == id).Select(m => m.UserId).Concat(admins).ToHashSet());
    }

    public async Task<List<User>> GetUsersAsync(bool includeDeleted = false)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.Where(u => includeDeleted || u.DeletedAt == null).OrderBy(u => u.Name).ToListAsync();
    }

    public async Task<User?> GetUserByUsernameAsync(string username)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.FirstOrDefaultAsync(u => u.Username == username && u.DeletedAt == null);
    }

    public async Task<bool> SetAvatarAsync(int userId, string? avatar)
    {
        if (avatar is not null && !AvatarCatalog.Ids.Contains(avatar)) return false;
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Avatar, avatar)) > 0;
    }

    public async Task<SystemSetting> GetSystemSettingAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.SystemSettings.FirstOrDefaultAsync() ?? new SystemSetting();
    }
}

public record TaskSaveResult(bool Success, int TaskId, string? Error)
{
    public static TaskSaveResult Ok(int id) => new(true, id, null);
    public static TaskSaveResult Fail(string error) => new(false, 0, error);
}

public record SprintReportItem(KanbanTask Item, bool CanView, bool Finished);
public record SprintReport(Sprint Sprint, List<SprintReportItem> Items, Burndown Burndown);

public record BulkSkip(string Key, string Reason);

public record BulkResult(int Updated, int Skipped, List<BulkSkip> Details, string? Error);

public record SupportDashboard(SupportSummary Summary, List<KanbanTask> OldestTasks);

public record TriageItem(KanbanTask Report, DateTime CreatedAt, string? FilerName, int FileCount);

public record MyWorkData(User Me, List<KanbanTask> Mine, List<TaskComment> Mentions, List<TaskActivity> Changes, DateTime ChangesSince,
    List<Sprint> ActiveSprints);
