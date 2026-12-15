using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class BoardAccessTests
{
    public static IEnumerable<object[]> Levels => Enum.GetValues<BoardLevel>().Select(l => new object[] { l });

    [Theory]
    [MemberData(nameof(Levels))]
    public void Everyone_on_a_board_can_view_and_comment(BoardLevel level)
    {
        Assert.True(BoardAccess.Can(level, BoardPermission.View));
        Assert.True(BoardAccess.Can(level, BoardPermission.Comment));
    }

    [Fact]
    public void Viewer_cannot_change_anything()
    {
        foreach (var p in new[] { BoardPermission.Create, BoardPermission.Edit, BoardPermission.Delete, BoardPermission.PlanSprints, BoardPermission.LogTime, BoardPermission.ManageBoard })
        {
            Assert.False(BoardAccess.Can(BoardLevel.Viewer, p), p.ToString());
        }
    }

    [Fact]
    public void Contributor_works_on_items_but_does_not_manage_the_board()
    {
        foreach (var p in new[] { BoardPermission.Create, BoardPermission.Edit, BoardPermission.Delete, BoardPermission.PlanSprints, BoardPermission.LogTime })
        {
            Assert.True(BoardAccess.Can(BoardLevel.Contributor, p), p.ToString());
        }
        Assert.False(BoardAccess.Can(BoardLevel.Contributor, BoardPermission.ManageBoard));
    }

    [Fact]
    public void Manager_can_do_everything()
    {
        foreach (var p in Enum.GetValues<BoardPermission>()) Assert.True(BoardAccess.Can(BoardLevel.Manager, p), p.ToString());
    }

    [Fact]
    public void Each_level_includes_everything_the_lower_one_can_do()
    {
        foreach (var p in Enum.GetValues<BoardPermission>())
        {
            Assert.True(!BoardAccess.Can(BoardLevel.Viewer, p) || BoardAccess.Can(BoardLevel.Contributor, p), p.ToString());
            Assert.True(!BoardAccess.Can(BoardLevel.Contributor, p) || BoardAccess.Can(BoardLevel.Manager, p), p.ToString());
        }
    }

    [Fact]
    public void Admins_can_do_everything_on_any_board_even_without_membership()
    {
        foreach (var p in Enum.GetValues<BoardPermission>()) Assert.True(BoardAccess.Can(UserRole.Admin, null, p), p.ToString());
    }

    [Theory]
    [InlineData(UserRole.Member)]
    [InlineData(UserRole.ProductManager)]
    [InlineData(UserRole.Developer)]
    [InlineData(UserRole.SupportAgent)]
    public void Other_roles_need_a_membership(UserRole role)
    {
        foreach (var p in Enum.GetValues<BoardPermission>()) Assert.False(BoardAccess.Can(role, null, p), p.ToString());
        Assert.True(BoardAccess.Can(role, BoardLevel.Viewer, BoardPermission.View));
        Assert.False(BoardAccess.Can(role, BoardLevel.Viewer, BoardPermission.Edit));
        Assert.True(BoardAccess.Can(role, BoardLevel.Manager, BoardPermission.ManageBoard));
    }

    [Fact]
    public void Levels_are_stored_by_number_so_the_order_is_fixed()
    {
        Assert.Equal(0, (int)BoardLevel.Viewer);
        Assert.Equal(1, (int)BoardLevel.Contributor);
        Assert.Equal(2, (int)BoardLevel.Manager);
    }

    [Fact]
    public void Every_level_has_a_label_and_a_description()
    {
        foreach (var l in Enum.GetValues<BoardLevel>())
        {
            Assert.False(string.IsNullOrWhiteSpace(BoardAccess.Label(l)));
            Assert.False(string.IsNullOrWhiteSpace(BoardAccess.Description(l)));
        }
    }
}
