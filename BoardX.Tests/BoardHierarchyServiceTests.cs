using BoardX.Helpers;
using BoardX.Models;
using BoardX.Services;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Tests;

public class BoardHierarchyServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly KanbanService _service;
    private readonly int _admin;
    private readonly int _boardA;
    private readonly int _boardB;

    public BoardHierarchyServiceTests()
    {
        _service = _db.Service();
        _admin = _db.AddUser("admin", UserRole.Admin);
        _boardA = _db.AddBoard("Alpha", "AL");
        _boardB = _db.AddBoard("Beta", "BE");
    }

    public void Dispose() => _db.Dispose();

    private KanbanTask Edited(int id, Action<KanbanTask> change)
    {
        using var ctx = _db.CreateDbContext();
        var t = ctx.KanbanTasks.Include(x => x.BlockedBy).AsNoTracking().First(x => x.Id == id);
        var copy = new KanbanTask
        {
            Id = t.Id, BoardId = t.BoardId, Type = t.Type, Title = t.Title, Description = t.Description, Status = t.Status,
            Priority = t.Priority, ParentId = t.ParentId, UserId = t.UserId, SprintId = t.SprintId, Estimate = t.Estimate,
            Discipline = t.Discipline, IsBug = t.IsBug,
            BlockedBy = t.BlockedBy.Select(b => new KanbanTask { Id = b.Id }).ToList()
        };
        change(copy);
        return copy;
    }

    private Task<TaskSaveResult> Save(KanbanTask task) => _service.UpdateTaskAsync(task, [], [], [], _admin);

    private KanbanTask Load(int id)
    {
        using var ctx = _db.CreateDbContext();
        return ctx.KanbanTasks.Include(t => t.Board).Include(t => t.BlockedBy).AsNoTracking().First(t => t.Id == id);
    }

    private (int Business, int Product, int Technical) Tree(int board)
    {
        var business = _db.AddItem(board, WorkItemType.Business, "Requirement", _admin);
        var product = _db.AddItem(board, WorkItemType.Product, "Feature", _admin, business);
        var technical = _db.AddItem(board, WorkItemType.Technical, "Task", _admin, product);
        return (business, product, technical);
    }

    [Fact]
    public async Task Moving_the_top_item_moves_the_whole_tree_with_new_keys()
    {
        var (business, product, technical) = Tree(_boardA);

        var result = await Save(Edited(business, t => t.BoardId = _boardB));

        Assert.True(result.Success, result.Error);
        Assert.Equal(["BE-1", "BE-2", "BE-3"], new[] { business, product, technical }.Select(id => Load(id).Key));
        Assert.All(new[] { business, product, technical }, id => Assert.Equal(_boardB, Load(id).BoardId));

        using var ctx = _db.CreateDbContext();
        Assert.Equal(4, ctx.Boards.First(b => b.Id == _boardB).NextNumber);
        Assert.Equal(4, ctx.Boards.First(b => b.Id == _boardA).NextNumber);
        Assert.Equal(3, ctx.TaskActivities.Count(a => a.Kind == ActivityKinds.Board));
    }

    [Fact]
    public async Task A_child_cannot_be_moved_away_from_its_parent()
    {
        var (_, product, _) = Tree(_boardA);

        var result = await Save(Edited(product, t => t.BoardId = _boardB));

        Assert.False(result.Success);
        Assert.Equal(HierarchyRules.ParentBoardError(_boardB, _boardA), result.Error);
        Assert.Equal(_boardA, Load(product).BoardId);
    }

    [Fact]
    public async Task A_child_can_be_detached_and_moved_taking_its_own_children()
    {
        var (_, product, technical) = Tree(_boardA);

        var result = await Save(Edited(product, t => { t.ParentId = null; t.BoardId = _boardB; }));

        Assert.True(result.Success, result.Error);
        Assert.Null(Load(product).ParentId);
        Assert.Equal(_boardB, Load(product).BoardId);
        Assert.Equal(_boardB, Load(technical).BoardId);
    }

    [Fact]
    public async Task Moved_items_leave_their_sprint()
    {
        int sprintId;
        using (var ctx = _db.CreateDbContext())
        {
            var sprint = new Sprint { BoardId = _boardA, Name = "S1", State = SprintState.Active, StartDate = DateTime.Today, EndDate = DateTime.Today.AddDays(14) };
            ctx.Sprints.Add(sprint);
            ctx.SaveChanges();
            sprintId = sprint.Id;
        }
        var business = _db.AddItem(_boardA, WorkItemType.Business, "Requirement", _admin);
        var product = _db.AddItem(_boardA, WorkItemType.Product, "Feature", _admin, business);
        var technical = _db.AddItem(_boardA, WorkItemType.Technical, "Task", _admin, product, sprintId);

        var result = await Save(Edited(business, t => t.BoardId = _boardB));

        Assert.True(result.Success, result.Error);
        Assert.Null(Load(technical).SprintId);
    }

    [Fact]
    public async Task Blocking_links_that_would_cross_boards_are_dropped_but_links_inside_the_tree_stay()
    {
        var (business, product, technical) = Tree(_boardA);
        var second = _db.AddItem(_boardA, WorkItemType.Technical, "Second task", _admin, product);
        var outsider = _db.AddItem(_boardA, WorkItemType.Technical, "Elsewhere", _admin);
        _db.Block(second, technical);
        _db.Block(outsider, technical);

        var result = await Save(Edited(business, t => t.BoardId = _boardB));

        Assert.True(result.Success, result.Error);
        Assert.Equal([technical], Load(second).BlockedBy.Select(b => b.Id));
        Assert.Empty(Load(outsider).BlockedBy);
    }

    [Fact]
    public async Task A_new_child_must_be_on_its_parents_board()
    {
        var (_, product, _) = Tree(_boardA);

        var result = await _service.CreateTaskAsync(
            new KanbanTask { BoardId = _boardB, Type = WorkItemType.Technical, Title = "Stray", ParentId = product, UserId = _admin, Status = KanbanTaskStatus.ToDo },
            [], [], [], _admin);

        Assert.False(result.Success);
        Assert.Equal(HierarchyRules.ParentBoardError(_boardB, _boardA), result.Error);
    }

    [Fact]
    public async Task A_new_child_on_the_parents_board_is_created()
    {
        var (_, product, _) = Tree(_boardA);

        var result = await _service.CreateTaskAsync(
            new KanbanTask { BoardId = _boardA, Type = WorkItemType.Technical, Title = "Fine", ParentId = product, UserId = _admin, Status = KanbanTaskStatus.ToDo },
            [], [], [], _admin);

        Assert.True(result.Success, result.Error);
    }

    [Fact]
    public async Task A_blocker_from_another_board_is_ignored_on_create()
    {
        var other = _db.AddItem(_boardA, WorkItemType.Technical, "Other board", _admin);

        var result = await _service.CreateTaskAsync(
            new KanbanTask
            {
                BoardId = _boardB, Type = WorkItemType.Technical, Title = "Blocked?", UserId = _admin, Status = KanbanTaskStatus.ToDo,
                BlockedBy = [new KanbanTask { Id = other }]
            },
            [], [], [], _admin);

        Assert.True(result.Success, result.Error);
        Assert.Empty(Load(result.TaskId).BlockedBy);
    }

    [Fact]
    public async Task Changing_the_board_of_a_blocked_item_drops_blockers_left_on_the_old_board()
    {
        var blocker = _db.AddItem(_boardA, WorkItemType.Technical, "Blocker", _admin);
        var blocked = _db.AddItem(_boardA, WorkItemType.Technical, "Blocked", _admin);
        _db.Block(blocked, blocker);

        var result = await Save(Edited(blocked, t => t.BoardId = _boardB));

        Assert.True(result.Success, result.Error);
        Assert.Equal(_boardB, Load(blocked).BoardId);
        Assert.Empty(Load(blocked).BlockedBy);
    }
}
