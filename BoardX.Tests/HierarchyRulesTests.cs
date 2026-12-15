using BoardX.Helpers;

namespace BoardX.Tests;

public class HierarchyRulesTests
{
    [Fact]
    public void A_child_on_its_parents_board_is_fine() => Assert.Null(HierarchyRules.ParentBoardError(3, 3));

    [Fact]
    public void A_child_on_another_board_is_refused() => Assert.NotNull(HierarchyRules.ParentBoardError(3, 4));

    [Fact]
    public void Blockers_must_share_the_board()
    {
        Assert.True(HierarchyRules.SameBoard(1, 1));
        Assert.False(HierarchyRules.SameBoard(1, 2));
    }
}
