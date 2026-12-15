using BoardX.Helpers;
using BoardX.Models;
using BoardX.Services;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Tests;

public class BoardAdminServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly BoardAdminService _admin;
    private readonly KanbanService _kanban;
    private readonly int _root, _pm, _pmContributor, _devManager, _alice, _bob, _boardA;

    public BoardAdminServiceTests()
    {
        _admin = new BoardAdminService(_db);
        _kanban = _db.Service();
        _root = _db.AddUser("root", UserRole.Admin);
        _pm = _db.AddUser("pm", UserRole.ProductManager);
        _pmContributor = _db.AddUser("pmc", UserRole.ProductManager);
        _devManager = _db.AddUser("devm", UserRole.Developer);
        _alice = _db.AddUser("alice", UserRole.Member);
        _bob = _db.AddUser("bob", UserRole.Member);
        _boardA = _db.AddBoard("Alpha", "AL");
        _db.AddMember(_boardA, _pm, BoardLevel.Manager);
        _db.AddMember(_boardA, _pmContributor, BoardLevel.Contributor);
        _db.AddMember(_boardA, _devManager, BoardLevel.Manager);
        _db.AddMember(_boardA, _alice, BoardLevel.Contributor);
    }

    public void Dispose() => _db.Dispose();

    private async Task<List<int>> MemberIdsAsync(int boardId)
    {
        await using var ctx = _db.CreateDbContext();
        return await ctx.BoardMembers.Where(m => m.BoardId == boardId).Select(m => m.UserId).OrderBy(x => x).ToListAsync();
    }

    [Fact]
    public async Task OnlyAManagerWithTheRightRoleSeesAndChangesMembers()
    {
        Assert.Equal(4, (await _admin.GetMembersAsync(_boardA, _pm)).Count);
        Assert.Equal(4, (await _admin.GetMembersAsync(_boardA, _root)).Count);
        Assert.Empty(await _admin.GetMembersAsync(_boardA, _pmContributor));
        Assert.Empty(await _admin.GetMembersAsync(_boardA, _devManager));
        Assert.Empty(await _admin.GetMembersAsync(_boardA, _alice));
        Assert.False((await _admin.AddMembersAsync(_boardA, [_bob], BoardLevel.Viewer, _alice)).Success);
        Assert.False((await _admin.AddMembersAsync(_boardA, [_bob], BoardLevel.Viewer, _devManager)).Success);
    }

    [Fact]
    public async Task Members_LeaveOutAdminsWhoAlreadyHaveARow()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            ctx.BoardMembers.Add(new BoardMember { BoardId = _boardA, UserId = _root, Level = BoardLevel.Contributor });
            await ctx.SaveChangesAsync();
        }
        Assert.DoesNotContain(await _admin.GetMembersAsync(_boardA, _pm), r => r.UserId == _root);
        Assert.Equal(4, (await _kanban.GetBoardsAsync(_pm, withMembers: true)).Single(b => b.Id == _boardA).Members.Count);
    }

    [Fact]
    public async Task Members_ListManagersFirstAndLeaveOutDeletedAccounts()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.Users.Where(u => u.Id == _alice).ExecuteUpdateAsync(u => u.SetProperty(x => x.DeletedAt, DateTime.UtcNow));
        }
        var rows = await _admin.GetMembersAsync(_boardA, _pm);
        Assert.DoesNotContain(rows, r => r.UserId == _alice);
        Assert.Equal(BoardLevel.Manager, rows[0].Level);
    }

    [Fact]
    public async Task AddMembers_AddsEveryoneAtTheChosenLevelAndSkipsAdminsAndDuplicates()
    {
        var result = await _admin.AddMembersAsync(_boardA, [_bob, _root, _alice, _bob], BoardLevel.Viewer, _pm);
        Assert.True(result.Success);
        Assert.Equal(new[] { _pm, _pmContributor, _devManager, _alice, _bob }.Order(), await MemberIdsAsync(_boardA));

        await using var ctx = _db.CreateDbContext();
        Assert.Equal(BoardLevel.Viewer, (await ctx.BoardMembers.FirstAsync(m => m.UserId == _bob)).Level);
        Assert.Equal(BoardLevel.Contributor, (await ctx.BoardMembers.FirstAsync(m => m.UserId == _alice)).Level);
    }

    [Fact]
    public async Task Addable_ExcludesMembersAdminsAndDeletedAccounts()
    {
        var gone = _db.AddUser("gone", UserRole.Member);
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.Users.Where(u => u.Id == gone).ExecuteUpdateAsync(u => u.SetProperty(x => x.DeletedAt, DateTime.UtcNow));
        }
        Assert.Equal([_bob], (await _admin.GetAddablePeopleAsync(_boardA, _pm)).Select(p => p.UserId));
    }

    [Fact]
    public async Task SetLevel_ChangesAMembersLevel()
    {
        Assert.True((await _admin.SetLevelAsync(_boardA, _alice, BoardLevel.Viewer, _pm)).Success);
        await using var ctx = _db.CreateDbContext();
        Assert.Equal(BoardLevel.Viewer, (await ctx.BoardMembers.FirstAsync(m => m.UserId == _alice)).Level);
        Assert.False((await _admin.SetLevelAsync(_boardA, _alice, BoardLevel.Manager, _alice)).Success);
    }

    [Fact]
    public async Task LastManager_StaysUnlessAnAdminChangesIt()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.BoardMembers.Where(m => m.UserId == _devManager).ExecuteDeleteAsync();
        }
        Assert.Equal("A board needs at least one manager.", (await _admin.SetLevelAsync(_boardA, _pm, BoardLevel.Contributor, _pm)).Error);
        Assert.Equal("A board needs at least one manager.", (await _admin.RemoveMemberAsync(_boardA, _pm, null, _pm)).Error);
        Assert.True((await _admin.SetLevelAsync(_boardA, _pm, BoardLevel.Contributor, _root)).Success);
    }

    [Fact]
    public async Task Remove_NeedsAHandoverWhenTheyHaveItemsAndMovesThemToSomeoneOnTheBoard()
    {
        var item = _db.AddItem(_boardA, WorkItemType.Technical, "Alice's", _alice);
        var impact = await _admin.GetRemovalImpactAsync(_boardA, _alice, _pm);
        Assert.Equal(1, impact.Assigned);

        Assert.Equal("Choose who takes over their items.", (await _admin.RemoveMemberAsync(_boardA, _alice, null, _pm)).Error);
        Assert.Equal("Choose someone who is on this board to take over their items.", (await _admin.RemoveMemberAsync(_boardA, _alice, _bob, _pm)).Error);
        Assert.Contains(_alice, await MemberIdsAsync(_boardA));

        Assert.True((await _admin.RemoveMemberAsync(_boardA, _alice, _pmContributor, _pm)).Success);
        Assert.DoesNotContain(_alice, await MemberIdsAsync(_boardA));
        await using var ctx = _db.CreateDbContext();
        Assert.Equal(_pmContributor, (await ctx.KanbanTasks.FirstAsync(t => t.Id == item)).UserId);
        Assert.Contains(await ctx.TaskActivities.Where(a => a.TaskId == item).ToListAsync(), a => a.Kind == ActivityKinds.Assignee && a.UserId == _pm);
    }

    [Fact]
    public async Task Remove_WithNothingAssigned_NeedsNoHandoverAndDropsAssociatesAndShares()
    {
        var other = _db.AddItem(_boardA, WorkItemType.Technical, "Pm's", _pm);
        await using (var ctx = _db.CreateDbContext())
        {
            var task = await ctx.KanbanTasks.Include(t => t.AssociatedUsers).FirstAsync(t => t.Id == other);
            task.AssociatedUsers.Add(await ctx.Users.FirstAsync(u => u.Id == _alice));
            await ctx.SaveChangesAsync();
        }
        var privateItem = _db.AddItem(_boardA, WorkItemType.Technical, "Secret", _pm);
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.KanbanTasks.Where(t => t.Id == privateItem).ExecuteUpdateAsync(u => u.SetProperty(t => t.IsPrivate, true).SetProperty(t => t.OwnerId, _pm));
            ctx.TaskShares.Add(new TaskShare { TaskId = privateItem, UserId = _alice, Permission = TaskPermission.View });
            await ctx.SaveChangesAsync();
        }

        Assert.True((await _admin.RemoveMemberAsync(_boardA, _alice, null, _pm)).Success);
        await using var check = _db.CreateDbContext();
        Assert.Empty((await check.KanbanTasks.Include(t => t.AssociatedUsers).FirstAsync(t => t.Id == other)).AssociatedUsers);
        Assert.Empty(await check.TaskShares.Where(s => s.UserId == _alice).ToListAsync());
    }

    [Fact]
    public async Task Remove_ReportsPrivateItemsTheyOwnAndKeepsThem()
    {
        var secret = _db.AddItem(_boardA, WorkItemType.Technical, "Alice's secret", _alice);
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.KanbanTasks.Where(t => t.Id == secret).ExecuteUpdateAsync(u => u.SetProperty(t => t.IsPrivate, true).SetProperty(t => t.OwnerId, _alice));
        }
        var impact = await _admin.GetRemovalImpactAsync(_boardA, _alice, _pm);
        Assert.Equal(new MemberRemovalImpact(0, 1), impact);
        Assert.True((await _admin.RemoveMemberAsync(_boardA, _alice, null, _pm)).Success);
        await using var check = _db.CreateDbContext();
        Assert.Equal(_alice, (await check.KanbanTasks.FirstAsync(t => t.Id == secret)).OwnerId);
    }

    [Fact]
    public async Task HandoverCandidates_AreTheOtherMembersAndAdmins()
    {
        var people = await _admin.GetHandoverCandidatesAsync(_boardA, _alice, _pm);
        Assert.Equal(new[] { _root, _pm, _pmContributor, _devManager }.Order(), people.Select(p => p.UserId).Order());
    }

    [Fact]
    public async Task CreateBoard_NeedsTheRolePermissionAndMakesTheCreatorManager()
    {
        var board = new Board { Name = "Gamma", KeyPrefix = "ga", DefaultLevel = BoardLevel.Viewer, AutoJoinNewUsers = true };
        Assert.Equal("You can't manage this board.", (await _kanban.SaveBoardAsync(board, _alice)).Error);
        Assert.Equal("You can't manage this board.", (await _kanban.SaveBoardAsync(new Board { Name = "Gamma", KeyPrefix = "GA" }, _devManager)).Error);

        var result = await _kanban.SaveBoardAsync(board, _pm);
        Assert.True(result.Success);
        await using var ctx = _db.CreateDbContext();
        var saved = await ctx.Boards.Include(b => b.Members).FirstAsync(b => b.Id == result.TaskId);
        Assert.Equal("GA", saved.KeyPrefix);
        Assert.Equal(BoardLevel.Viewer, saved.DefaultLevel);
        Assert.True(saved.AutoJoinNewUsers);
        var creator = Assert.Single(saved.Members);
        Assert.Equal((_pm, BoardLevel.Manager), (creator.UserId, creator.Level));
    }

    [Fact]
    public async Task EditBoard_NeedsBeingItsManager()
    {
        Board Edit(string name) => new() { Id = _boardA, Name = name, KeyPrefix = "AL", DefaultLevel = BoardLevel.Viewer };
        Assert.False((await _kanban.SaveBoardAsync(Edit("By contributor"), _pmContributor)).Success);
        Assert.False((await _kanban.SaveBoardAsync(Edit("By dev manager"), _devManager)).Success);
        Assert.True((await _kanban.SaveBoardAsync(Edit("By manager"), _pm)).Success);
        Assert.True((await _kanban.SaveBoardAsync(Edit("By admin"), _root)).Success);

        await using var ctx = _db.CreateDbContext();
        var saved = await ctx.Boards.FirstAsync(b => b.Id == _boardA);
        Assert.Equal("By admin", saved.Name);
        Assert.Equal(BoardLevel.Viewer, saved.DefaultLevel);
    }

    [Fact]
    public async Task BoardSettings_NeedBeingItsManager()
    {
        Assert.False(await _kanban.SaveWipLimitsAsync(_boardA, new() { [KanbanTaskStatus.InProgress] = 3 }, _pmContributor));
        Assert.True(await _kanban.SaveWipLimitsAsync(_boardA, new() { [KanbanTaskStatus.InProgress] = 3 }, _pm));
        Assert.False(await _kanban.SetGitLabSecretAsync(_boardA, "x", _alice));
        Assert.True(await _kanban.SetGitLabSecretAsync(_boardA, "x", _pm));
    }

    [Fact]
    public async Task Labels_StayWithAdmins()
    {
        Assert.Equal("You can't change labels.", await _kanban.SaveLabelAsync(new Label { Name = "Urgent", Color = LabelColors.All[0] }, _pm));
        Assert.Null(await _kanban.SaveLabelAsync(new Label { Name = "Urgent", Color = LabelColors.All[0] }, _root));
        var id = (await _kanban.GetLabelsAsync()).First().Id;
        Assert.False(await _kanban.DeleteLabelAsync(id, _pm));
        Assert.True(await _kanban.DeleteLabelAsync(id, _root));
    }

    [Fact]
    public async Task BoardsPage_ListsMemberCountsWithoutDeletedAccounts()
    {
        await using (var ctx = _db.CreateDbContext())
        {
            await ctx.Users.Where(u => u.Id == _alice).ExecuteUpdateAsync(u => u.SetProperty(x => x.DeletedAt, DateTime.UtcNow));
        }
        var board = (await _kanban.GetBoardsAsync(_pm, withMembers: true)).Single(b => b.Id == _boardA);
        Assert.Equal(3, board.Members.Count);
    }
}
