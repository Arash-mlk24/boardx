using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class AccessContextTests
{
    private static AccessContext For(UserRole role, params (int Board, BoardLevel Level)[] levels) =>
        new(1, role, levels.ToDictionary(l => l.Board, l => l.Level));

    [Fact]
    public void Admin_IsManagerOnEveryBoardWithoutBeingAMember()
    {
        var admin = For(UserRole.Admin);
        Assert.Equal(BoardLevel.Manager, admin.LevelOn(99));
        Assert.True(admin.CanSee(99));
        Assert.True(admin.Can(BoardPermission.ManageBoard, 99));
    }

    [Fact]
    public void NonMember_SeesNothing()
    {
        var member = For(UserRole.Member, (1, BoardLevel.Contributor));
        Assert.Null(member.LevelOn(2));
        Assert.False(member.CanSee(2));
        Assert.False(member.Can(BoardPermission.Create, 2));
    }

    [Theory]
    [InlineData(BoardLevel.Viewer, true, false, false)]
    [InlineData(BoardLevel.Contributor, true, true, false)]
    [InlineData(BoardLevel.Manager, true, true, true)]
    public void Levels_UnlockMoreOnTheirOwnBoardOnly(BoardLevel level, bool view, bool edit, bool manage)
    {
        var access = For(UserRole.Member, (1, level));
        Assert.Equal(view, access.Can(BoardPermission.View, 1));
        Assert.Equal(edit, access.Can(BoardPermission.Edit, 1));
        Assert.Equal(manage, access.Can(BoardPermission.ManageBoard, 1));
        Assert.False(access.Can(BoardPermission.Edit, 2));
    }

    [Fact]
    public void MemberBoardIds_ListsOnlyTheBoardsTheUserBelongsTo()
    {
        var access = For(UserRole.Member, (3, BoardLevel.Viewer), (5, BoardLevel.Manager));
        Assert.Equal([3, 5], access.MemberBoardIds.Order());
    }

    [Fact]
    public void ItemChecks_NeedTheBoardLevelAsWellAsRoleAndSharing()
    {
        var item = new KanbanTask { Type = WorkItemType.Technical, BoardId = 1 };
        Assert.True(item.CanView(For(UserRole.Developer, (1, BoardLevel.Viewer))));
        Assert.False(item.CanEdit(For(UserRole.Developer, (1, BoardLevel.Viewer))));
        Assert.True(item.CanEdit(For(UserRole.Developer, (1, BoardLevel.Contributor))));
        Assert.False(item.CanView(For(UserRole.Developer, (2, BoardLevel.Manager))));
        Assert.True(item.CanDelete(For(UserRole.Admin)));
    }

    [Fact]
    public void ReminderFilter_DropsPeopleWhoLeftTheBoard()
    {
        var kept = new KanbanTask { BoardId = 1, UserId = 10 };
        var lost = new KanbanTask { BoardId = 2, UserId = 10 };
        var admin = new KanbanTask { BoardId = 2, UserId = 11 };
        var result = DueReminders.ForPeopleWithAccess([kept, lost, admin], new HashSet<(int, int)> { (1, 10) }, new HashSet<int> { 11 });
        Assert.Equal([kept, admin], result);
    }
}
