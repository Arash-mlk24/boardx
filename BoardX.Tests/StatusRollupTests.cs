using BoardX.Helpers;
using BoardX.Models;
using static BoardX.Models.KanbanTaskStatus;

namespace BoardX.Tests;

public class StatusRollupTests
{
    private static KanbanTaskStatus? Compute(WorkItemType type, KanbanTaskStatus parent, params KanbanTaskStatus[] children) =>
        StatusRollup.Compute(type, parent, children);

    [Fact]
    public void NoChildren_LeavesParentAlone() =>
        Assert.Null(Compute(WorkItemType.Product, InProgress));

    [Fact]
    public void AllChildrenToDo_LeavesParentAlone() =>
        Assert.Null(Compute(WorkItemType.Business, ToDo, ToDo, ToDo));

    [Fact]
    public void AnyChildStarted_MovesParentToInProgress() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Business, ToDo, ToDo, InProgress));

    [Fact]
    public void ChildInReview_WhileOthersToDo_IsInProgress() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Product, ToDo, Review, ToDo));

    [Fact]
    public void AllReviewOrDone_MovesParentToReview() =>
        Assert.Equal(Review, Compute(WorkItemType.Product, InProgress, Review, Done));

    [Theory]
    [InlineData(WorkItemType.Business)]
    [InlineData(WorkItemType.Product)]
    public void AllDone_StopsBusinessAndProductAtReview(WorkItemType type) =>
        Assert.Equal(Review, Compute(type, InProgress, Done, Done));

    [Fact]
    public void AllDone_ParentAlreadyConfirmedDone_StaysDone() =>
        Assert.Null(Compute(WorkItemType.Product, Done, Done, Done));

    [Fact]
    public void ChildReopened_UnderDoneParent_MovesParentBackToInProgress() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Business, Done, Done, InProgress));

    [Fact]
    public void NewToDoChild_UnderDoneParent_ReopensParent() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Product, Done, Done, ToDo));

    [Fact]
    public void NewToDoChild_UnderReviewParent_ReopensParent() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Product, Review, ToDo));

    [Fact]
    public void SameStatus_ReturnsNull() =>
        Assert.Null(Compute(WorkItemType.Product, InProgress, InProgress, ToDo));

    [Fact]
    public void TopLevelTypes_HaveNoParent()
    {
        Assert.Empty(StatusRollup.ParentTypesFor(WorkItemType.Business));
        Assert.Empty(StatusRollup.ParentTypesFor(WorkItemType.Support));
    }

    [Fact]
    public void ProductItems_CanSitUnderBusinessOrSupport() =>
        Assert.Equal([WorkItemType.Business, WorkItemType.Support], StatusRollup.ParentTypesFor(WorkItemType.Product));

    [Fact]
    public void TechnicalTasks_SitUnderProduct() =>
        Assert.Equal([WorkItemType.Product], StatusRollup.ParentTypesFor(WorkItemType.Technical));

    [Theory]
    [InlineData(WorkItemType.Business, WorkItemType.Product)]
    [InlineData(WorkItemType.Support, WorkItemType.Product)]
    [InlineData(WorkItemType.Product, WorkItemType.Technical)]
    public void ChildType_IsOneLevelDown(WorkItemType type, WorkItemType expected) =>
        Assert.Equal(expected, StatusRollup.ChildTypeFor(type));

    [Fact]
    public void SupportReport_StopsAtReviewLikeBusiness() =>
        Assert.Equal(Review, Compute(WorkItemType.Support, InProgress, Done, Done));

    [Fact]
    public void ChildInDiscoveryCountsAsNotStarted() =>
        Assert.Null(Compute(WorkItemType.Business, Discovery, Discovery, ToDo));

    [Fact]
    public void ChildInTesting_KeepsParentInProgress() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Product, ToDo, Testing, Done));

    [Fact]
    public void ParentInTesting_IsNotPulledBack() =>
        Assert.Null(Compute(WorkItemType.Product, Testing, Done, Done));

    [Fact]
    public void FinishedParent_ReopensWhenEveryChildIsBackInDiscovery() =>
        Assert.Equal(InProgress, Compute(WorkItemType.Business, Review, Discovery));

    [Fact]
    public void UncheckedCriteria_IgnoresEmptyTemplateLine()
    {
        Assert.False(WorkItemTemplates.HasUncheckedCriteria("## Acceptance criteria\n\n- [ ] \n"));
        Assert.True(WorkItemTemplates.HasUncheckedCriteria("- [x] Shows avatar\n- [ ] Saves bio\n"));
    }
}
