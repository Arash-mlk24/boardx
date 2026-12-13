using BoardX.Helpers;
using BoardX.Models;
using static BoardX.Models.KanbanTaskStatus;

namespace BoardX.Tests;

public class BoardListsTests
{
    [Fact]
    public void WithoutAFilter_EveryListShows() =>
        Assert.Equal([Discovery, ToDo, InProgress, Review, Testing, Done], BoardLists.For([]));

    [Fact]
    public void BusinessOnly_HidesTesting() =>
        Assert.Equal([Discovery, ToDo, InProgress, Review, Done], BoardLists.For([WorkItemType.Business]));

    [Fact]
    public void SupportOnly_MatchesBusiness() =>
        Assert.Equal(BoardLists.For(WorkItemType.Business), BoardLists.For(WorkItemType.Support));

    [Fact]
    public void TechnicalOnly_HidesDiscovery() =>
        Assert.Equal([ToDo, InProgress, Review, Testing, Done], BoardLists.For([WorkItemType.Technical]));

    [Fact]
    public void ProductUsesEveryList() =>
        Assert.Equal(BoardLists.All, BoardLists.For([WorkItemType.Product]));

    [Fact]
    public void SeveralTypes_ShowTheUnionInBoardOrder() =>
        Assert.Equal(BoardLists.All, BoardLists.For([WorkItemType.Business, WorkItemType.Technical]));

    [Theory]
    [InlineData(WorkItemType.Business, Discovery)]
    [InlineData(WorkItemType.Support, Discovery)]
    [InlineData(WorkItemType.Product, Discovery)]
    [InlineData(WorkItemType.Technical, ToDo)]
    public void NewItemsStartInTheRightList(WorkItemType type, KanbanTaskStatus expected) =>
        Assert.Equal(expected, BoardLists.StartFor(type));

    [Theory]
    [InlineData(Discovery, WorkItemType.Technical, ToDo)]
    [InlineData(Testing, WorkItemType.Business, InProgress)]
    [InlineData(Testing, WorkItemType.Support, InProgress)]
    [InlineData(Testing, WorkItemType.Product, Testing)]
    [InlineData(Review, WorkItemType.Technical, Review)]
    public void AnItemWhoseListDoesNotApplyMovesToTheClosestOne(KanbanTaskStatus current, WorkItemType type, KanbanTaskStatus expected) =>
        Assert.Equal(expected, BoardLists.Nearest(current, type));

    [Fact]
    public void WipLimitsKeepBoardOrder() =>
        Assert.Equal("Discovery=2;InProgress=3;Testing=1",
            SprintRules.FormatWipLimits(new Dictionary<KanbanTaskStatus, int> { [Testing] = 1, [InProgress] = 3, [Discovery] = 2 }));

    [Theory]
    [InlineData("merged", Testing, Done)]
    [InlineData("opened", Discovery, Review)]
    [InlineData("opened", Testing, null)]
    public void GitLabMovesFollowBoardOrder(string state, KanbanTaskStatus current, KanbanTaskStatus? expected)
    {
        var ev = new GitLabEvent(GitLabEventKind.MergeRequest, "u", "t", "b", state, false, null, "");
        Assert.Equal(expected, GitLabEvents.TargetStatus(ev, current));
    }
}
