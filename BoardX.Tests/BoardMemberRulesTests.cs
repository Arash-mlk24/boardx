using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class BoardMemberRulesTests
{
    [Theory]
    [InlineData(false, BoardLevel.Manager, BoardLevel.Contributor, 0, true)]
    [InlineData(false, BoardLevel.Manager, null, 0, true)]
    [InlineData(false, BoardLevel.Manager, BoardLevel.Contributor, 1, false)]
    [InlineData(false, BoardLevel.Manager, BoardLevel.Manager, 0, false)]
    [InlineData(false, BoardLevel.Contributor, BoardLevel.Viewer, 0, false)]
    [InlineData(true, BoardLevel.Manager, null, 0, false)]
    public void LastManager_CannotBeDemotedOrRemovedByANonAdmin(bool admin, BoardLevel current, BoardLevel? next, int others, bool refused) =>
        Assert.Equal(refused, BoardMemberRules.LastManagerError(admin, current, next, others) is not null);

    [Fact]
    public void Handover_NeedsSomeoneWhoCanStillOpenTheBoard()
    {
        Assert.Null(BoardMemberRules.HandoverError(0, null, 1, false));
        Assert.Equal("Choose who takes over their items.", BoardMemberRules.HandoverError(2, null, 1, false));
        Assert.Equal("Choose another user to take over their items.", BoardMemberRules.HandoverError(2, 1, 1, true));
        Assert.Equal("Choose someone who is on this board to take over their items.", BoardMemberRules.HandoverError(2, 5, 1, false));
        Assert.Null(BoardMemberRules.HandoverError(2, 5, 1, true));
    }
}
