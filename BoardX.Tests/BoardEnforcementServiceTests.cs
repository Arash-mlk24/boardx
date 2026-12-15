using BoardX.Helpers;
using BoardX.Models;
using BoardX.Services;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Tests;

public class BoardEnforcementServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly KanbanService _service;
    private readonly int _admin, _alice, _vic, _nina, _boardA, _boardB, _itemA, _itemB;

    public BoardEnforcementServiceTests()
    {
        _service = _db.Service();
        _admin = _db.AddUser("admin", UserRole.Admin);
        _alice = _db.AddUser("alice", UserRole.Member);
        _vic = _db.AddUser("vic", UserRole.Member);
        _nina = _db.AddUser("nina", UserRole.Member);
        _boardA = _db.AddBoard("Alpha", "AL");
        _boardB = _db.AddBoard("Beta", "BE");
        _db.AddMember(_boardA, _alice, BoardLevel.Contributor);
        _db.AddMember(_boardA, _vic, BoardLevel.Viewer);
        _db.AddMember(_boardB, _alice, BoardLevel.Viewer);
        _itemA = _db.AddItem(_boardA, WorkItemType.Technical, "On alpha", _alice);
        _itemB = _db.AddItem(_boardB, WorkItemType.Technical, "On beta", _admin);
    }

    public void Dispose() => _db.Dispose();

    private KanbanTask Edited(int id, Action<KanbanTask> change)
    {
        using var ctx = _db.CreateDbContext();
        var t = ctx.KanbanTasks.AsNoTracking().First(x => x.Id == id);
        var copy = new KanbanTask
        {
            Id = t.Id, BoardId = t.BoardId, Type = t.Type, Title = t.Title, Status = t.Status, Priority = t.Priority,
            UserId = t.UserId, ParentId = t.ParentId
        };
        change(copy);
        return copy;
    }

    private KanbanTask NewItem(int boardId, int assignee) =>
        new() { BoardId = boardId, Type = WorkItemType.Technical, Title = "New", UserId = assignee, Status = KanbanTaskStatus.ToDo };

    [Fact]
    public async Task GetTasks_ListsOnlyBoardsTheUserBelongsTo()
    {
        Assert.Equal([_itemA, _itemB], (await _service.GetTasksAsync(_alice)).Select(t => t.Id).Order());
        Assert.Equal([_itemA], (await _service.GetTasksAsync(_vic)).Select(t => t.Id));
        Assert.Empty(await _service.GetTasksAsync(_nina));
    }

    [Fact]
    public async Task GetTasks_ShowsAdminsEveryBoard() =>
        Assert.Equal(2, (await _service.GetTasksAsync(_admin)).Count);

    [Fact]
    public async Task Viewer_CannotEditOrDelete()
    {
        var result = await _service.UpdateTaskAsync(Edited(_itemA, t => t.Title = "Changed"), [], [], [], _vic);
        Assert.False(result.Success);
        Assert.False(await _service.DeleteTaskAsync(_itemA, _vic));
        Assert.True(await _service.DeleteTaskAsync(_itemA, _alice));
    }

    [Fact]
    public async Task Viewer_CanReadAndCommentButAStrangerCannot()
    {
        Assert.True((await _service.AddCommentAsync(_itemA, "Looks good", _vic)).Success);
        Assert.Single(await _service.GetCommentsAsync(_itemA, _vic));
        Assert.NotEmpty(await _service.GetActivityAsync(_itemA, _vic));

        Assert.False((await _service.AddCommentAsync(_itemA, "Hi", _nina)).Success);
        Assert.Empty(await _service.GetCommentsAsync(_itemA, _nina));
        Assert.Empty(await _service.GetActivityAsync(_itemA, _nina));
    }

    [Fact]
    public async Task Create_NeedsContributorOnTheBoard()
    {
        Assert.Equal("You can only view this board.", (await _service.CreateTaskAsync(NewItem(_boardA, _vic), [], [], [], _vic)).Error);
        Assert.Equal("Board not found.", (await _service.CreateTaskAsync(NewItem(_boardA, _nina), [], [], [], _nina)).Error);
        Assert.True((await _service.CreateTaskAsync(NewItem(_boardA, _alice), [], [], [], _alice)).Success);
        Assert.Equal("You can only view this board.", (await _service.CreateTaskAsync(NewItem(_boardB, _alice), [], [], [], _alice)).Error);
    }

    [Fact]
    public async Task Create_RefusesAnAssigneeOrAssociateWhoCannotOpenTheBoard()
    {
        Assert.Equal("Everyone on an item needs access to its board.", (await _service.CreateTaskAsync(NewItem(_boardA, _nina), [], [], [], _alice)).Error);
        Assert.False((await _service.CreateTaskAsync(NewItem(_boardA, _alice), [], [_nina], [], _alice)).Success);
        Assert.True((await _service.CreateTaskAsync(NewItem(_boardA, _alice), [], [_vic, _admin], [], _alice)).Success);
    }

    [Fact]
    public async Task PrivateItem_CannotBeSharedWithSomeoneWhoCannotOpenTheBoard()
    {
        var item = NewItem(_boardA, _alice);
        item.IsPrivate = true;
        var result = await _service.CreateTaskAsync(item, [], [], [new TaskShare { UserId = _nina, Permission = TaskPermission.View }], _alice);
        Assert.False(result.Success);
    }

    [Fact]
    public async Task Move_NeedsContributorOnTheTargetBoard()
    {
        var refused = await _service.UpdateTaskAsync(Edited(_itemA, t => t.BoardId = _boardB), [], [], [], _alice);
        Assert.Equal("You can only view this board.", refused.Error);
    }

    [Fact]
    public async Task Move_WorksWhenContributorOnBothBoards()
    {
        _db.AddMember(_boardB, _nina, BoardLevel.Contributor);
        _db.AddMember(_boardA, _nina, BoardLevel.Contributor);
        var item = _db.AddItem(_boardA, WorkItemType.Technical, "Nina's", _nina);

        var result = await _service.UpdateTaskAsync(Edited(item, t => t.BoardId = _boardB), [], [], [], _nina);
        Assert.True(result.Success);
        await using var ctx = _db.CreateDbContext();
        Assert.Equal(_boardB, ctx.KanbanTasks.First(t => t.Id == item).BoardId);
    }

    [Fact]
    public async Task Move_RefusesWhenAnAssigneeCannotOpenTheTargetBoard()
    {
        _db.AddMember(_boardB, _nina, BoardLevel.Contributor);
        var outsider = _db.AddItem(_boardA, WorkItemType.Technical, "Vic's", _vic);
        _db.AddMember(_boardA, _nina, BoardLevel.Contributor);

        var result = await _service.UpdateTaskAsync(Edited(outsider, t => t.BoardId = _boardB), [], [], [], _nina);
        Assert.Equal("Everyone on an item needs access to its board.", result.Error);
    }

    [Fact]
    public async Task Sprints_AreHiddenFromStrangersAndPlannedOnlyByContributors()
    {
        var sprint = new Sprint { BoardId = _boardA, Name = "S1", StartDate = DateTime.Today, EndDate = DateTime.Today.AddDays(13) };
        Assert.Equal("You can't manage sprints on this board.", (await _service.SaveSprintAsync(sprint, _vic)).Error);
        Assert.Equal("Board not found.", (await _service.SaveSprintAsync(sprint, _nina)).Error);

        var saved = await _service.SaveSprintAsync(sprint, _alice);
        Assert.True(saved.Success);

        Assert.Single(await _service.GetSprintsAsync(_boardA, _vic));
        Assert.Empty(await _service.GetSprintsAsync(_boardA, _nina));
        Assert.Empty(await _service.GetOpenSprintsAsync(_nina));
        Assert.Equal("Sprint not found.", (await _service.StartSprintAsync(saved.TaskId, _nina)).Error);
        Assert.Equal("You can't manage sprints on this board.", (await _service.StartSprintAsync(saved.TaskId, _vic)).Error);
        Assert.True((await _service.StartSprintAsync(saved.TaskId, _alice)).Success);
        Assert.NotNull(await _service.GetActiveSprintAsync(_boardA, _vic));
        Assert.Null(await _service.GetActiveSprintAsync(_boardA, _nina));
        Assert.Null(await _service.GetSprintReportAsync(saved.TaskId, _nina));
        Assert.NotNull(await _service.GetSprintReportAsync(saved.TaskId, _vic));
    }

    [Fact]
    public async Task FindByKey_OnlyAnswersForPeopleWhoCanSeeTheItem()
    {
        Assert.Equal(_itemA, (await _service.FindByKeyAsync("AL-1", _vic))?.Id);
        Assert.Null(await _service.FindByKeyAsync("AL-1", _nina));
        Assert.Null(await _service.FindByKeyAsync("BE-1", _vic));
    }

    [Fact]
    public async Task Boards_ListOnlyTheOnesYouBelongTo()
    {
        Assert.Equal(["Alpha"], (await _service.GetBoardsAsync(_vic)).Select(b => b.Name));
        Assert.Equal(["Alpha", "Beta"], (await _service.GetBoardsAsync(_alice)).Select(b => b.Name));
        Assert.Empty(await _service.GetBoardsAsync(_nina));
        await using var ctx = _db.CreateDbContext();
        Assert.Equal(await ctx.Boards.CountAsync(), (await _service.GetBoardsAsync(_admin)).Count);
    }

    [Fact]
    public async Task MyWork_LeavesOutBoardsYouAreNoLongerOn()
    {
        var onBeta = _db.AddItem(_boardB, WorkItemType.Technical, "Beta job", _nina);
        _db.AddMember(_boardA, _nina, BoardLevel.Contributor);
        var onAlpha = _db.AddItem(_boardA, WorkItemType.Technical, "Alpha job", _nina);

        var data = await _service.GetMyWorkAsync(_nina, markSeen: false);
        Assert.Equal([onAlpha], data.Mine.Select(t => t.Id));
        Assert.DoesNotContain(data.Mine, t => t.Id == onBeta);
    }

    [Fact]
    public async Task Triage_ShowsReportsOnlyFromYourBoards()
    {
        var onA = _db.AddItem(_boardA, WorkItemType.Support, "Report A", _alice);
        _db.AddItem(_boardB, WorkItemType.Support, "Report B", _alice);

        var queue = await _service.GetTriageQueueAsync(_alice);
        Assert.Equal(2, queue.Count);
        _db.AddMember(_boardA, _nina, BoardLevel.Contributor);
        Assert.Equal([onA], (await _service.GetTriageQueueAsync(_nina)).Select(i => i.Report.Id));
    }

    [Fact]
    public async Task SupportDashboard_CountsOnlyYourBoards()
    {
        _db.AddItem(_boardA, WorkItemType.Support, "Report A", _alice);
        _db.AddItem(_boardB, WorkItemType.Support, "Report B", _alice);
        _db.AddMember(_boardA, _nina, BoardLevel.Contributor);

        Assert.Equal(1, (await _service.GetSupportDashboardAsync(_nina, 4)).Summary.Open);
    }

    [Fact]
    public async Task ReleaseNotes_LeaveOutBoardsYouCannotSee()
    {
        var onA = _db.AddItem(_boardA, WorkItemType.Product, "Shipped A", _alice);
        var onB = _db.AddItem(_boardB, WorkItemType.Product, "Shipped B", _alice);
        await using (var ctx = _db.CreateDbContext())
        {
            foreach (var id in new[] { onA, onB })
            {
                await ctx.KanbanTasks.Where(t => t.Id == id).ExecuteUpdateAsync(u => u.SetProperty(t => t.Status, KanbanTaskStatus.Done));
                ctx.TaskActivities.Add(new TaskActivity { TaskId = id, UserId = _alice, Kind = ActivityKinds.Created });
            }
            await ctx.SaveChangesAsync();
        }

        var entries = await _service.GetFinishedItemsAsync(_vic, null, DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1));
        Assert.Equal([onA], entries.Select(e => e.Id));
    }

    [Fact]
    public async Task BulkAssign_SkipsBoardsTheAssigneeCannotOpen()
    {
        var carol = _db.AddUser("carol", UserRole.Member);
        _db.AddMember(_boardA, carol, BoardLevel.Contributor);
        _db.AddMember(_boardB, carol, BoardLevel.Contributor);
        var onBeta = _db.AddItem(_boardB, WorkItemType.Technical, "Beta", _admin);
        var result = await _service.BulkUpdateAsync([_itemA, onBeta], BulkKind.Assignee, _vic, carol);
        Assert.Equal(1, result.Updated);
        Assert.Equal(1, result.Skipped);
        Assert.Contains(result.Details, d => d.Reason == "They don't have access to this board.");
    }

    [Fact]
    public async Task BoardPeople_ListsMembersAndAdmins()
    {
        var people = await _service.GetBoardPeopleAsync(_alice);
        Assert.Equal([_admin, _alice, _vic], people[_boardA].Order());
        Assert.Equal([_admin, _alice], people[_boardB].Order());
        Assert.Equal([_boardA], (await _service.GetBoardPeopleAsync(_vic)).Keys);
    }

    [Fact]
    public async Task UsersWithAccess_CountsMembersAndAdminsOnly()
    {
        await using var ctx = _db.CreateDbContext();
        var allowed = await AccessLoader.UsersWithAccessAsync(ctx, _boardA, [_admin, _alice, _vic, _nina]);
        Assert.Equal([_admin, _alice, _vic], allowed.Order());
    }

    [Fact]
    public async Task AccessLoader_GivesADeletedUserNothing()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.Users.Where(u => u.Id == _alice).ExecuteUpdateAsync(u => u.SetProperty(x => x.DeletedAt, DateTime.UtcNow));
        }
        Assert.Empty(await _service.GetTasksAsync(_alice));
    }

    [Fact]
    public async Task NewUser_JoinsBoardsThatAutoJoinAtTheirDefaultLevel()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.Boards.Where(b => b.Id == _boardA).ExecuteUpdateAsync(u => u.SetProperty(b => b.AutoJoinNewUsers, true).SetProperty(b => b.DefaultLevel, BoardLevel.Viewer));
        }

        var result = await new UserAdminService(_db).CreateAsync("New Person", "newbie", "", UserRole.Member, "pw-123456", _admin);
        Assert.True(result.Success);

        await using var check = _db.CreateDbContext();
        var memberships = await check.BoardMembers.Where(m => m.User.Username == "newbie").ToListAsync();
        Assert.Equal([_boardA], memberships.Select(m => m.BoardId));
        Assert.Equal(BoardLevel.Viewer, memberships[0].Level);
    }
}
