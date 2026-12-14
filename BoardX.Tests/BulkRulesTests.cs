using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class BulkRulesTests
{
    [Fact]
    public void Status_SkipsListsTheTypeDoesNotUse()
    {
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Status, (int)KanbanTaskStatus.Discovery, WorkItemType.Technical, false, false, 1, null));
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Status, (int)KanbanTaskStatus.Testing, WorkItemType.Business, false, false, 1, null));
        Assert.Null(BulkRules.SkipReason(BulkKind.Status, (int)KanbanTaskStatus.InProgress, WorkItemType.Business, false, false, 1, null));
        Assert.Null(BulkRules.SkipReason(BulkKind.Status, (int)KanbanTaskStatus.Testing, WorkItemType.Product, false, false, 1, null));
    }

    [Fact]
    public void Assignee_SkipsPrivateItems()
    {
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Assignee, 3, WorkItemType.Technical, true, false, 1, null));
        Assert.Null(BulkRules.SkipReason(BulkKind.Assignee, 3, WorkItemType.Technical, false, false, 1, null));
    }

    [Fact]
    public void Sprint_NeedsAnEligibleItemOnTheSameBoard()
    {
        Assert.Null(BulkRules.SkipReason(BulkKind.Sprint, 5, WorkItemType.Technical, false, false, 1, sprintBoardId: 1));
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Sprint, 5, WorkItemType.Technical, false, false, 1, sprintBoardId: 2));
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Sprint, 5, WorkItemType.Business, false, false, 1, sprintBoardId: 1));
        Assert.NotNull(BulkRules.SkipReason(BulkKind.Sprint, 5, WorkItemType.Product, false, hasChildren: true, 1, sprintBoardId: 1));
    }

    [Fact]
    public void Sprint_BackToBacklogIsAlwaysAllowed() =>
        Assert.Null(BulkRules.SkipReason(BulkKind.Sprint, 0, WorkItemType.Business, false, true, 1, null));

    [Theory]
    [InlineData(BulkKind.Priority)]
    [InlineData(BulkKind.AddLabel)]
    public void PriorityAndLabels_NeverSkip(BulkKind kind) =>
        Assert.Null(BulkRules.SkipReason(kind, 1, WorkItemType.Support, true, true, 1, null));

    [Theory]
    [InlineData(0, 0, "Nothing needed changing.")]
    [InlineData(3, 0, "Updated {0} item(s).")]
    [InlineData(0, 2, "Nothing was changed. {1} item(s) skipped.")]
    [InlineData(3, 2, "Updated {0} item(s). {1} skipped.")]
    public void Summary_PicksTheRightSentence(int updated, int skipped, string expected) =>
        Assert.Equal(expected, BulkRules.Summary(updated, skipped));
}
