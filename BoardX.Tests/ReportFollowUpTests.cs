using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class ReportFollowUpTests
{
    [Theory]
    [InlineData(KanbanTaskStatus.Review, true)]
    [InlineData(KanbanTaskStatus.Done, true)]
    [InlineData(KanbanTaskStatus.InProgress, false)]
    [InlineData(KanbanTaskStatus.Discovery, false)]
    public void OnlyReviewAndDoneAreFinishStatuses(KanbanTaskStatus status, bool expected) =>
        Assert.Equal(expected, ReportFollowUp.IsFinishStatus(status));

    [Fact]
    public void RollUp_AlwaysTellsTheFiler()
    {
        Assert.True(ReportFollowUp.ShouldNotifyFiler(filerId: 5, actorId: 9, movedByPerson: false, assigneeId: 5, associatedIds: []));
        Assert.True(ReportFollowUp.ShouldNotifyFiler(5, null, false, 5, [5]));
    }

    [Fact]
    public void FilerWhoMadeTheChangeIsNotTold() =>
        Assert.False(ReportFollowUp.ShouldNotifyFiler(5, 5, false, 2, []));

    [Fact]
    public void PersonMovingTheCard_SkipsFilerAlreadyCoveredByTheStatusEmail()
    {
        Assert.False(ReportFollowUp.ShouldNotifyFiler(5, 9, true, assigneeId: 5, associatedIds: []));
        Assert.False(ReportFollowUp.ShouldNotifyFiler(5, 9, true, assigneeId: 2, associatedIds: [5]));
    }

    [Fact]
    public void PersonMovingTheCard_StillTellsFilerWhoIsNotAssigned() =>
        Assert.True(ReportFollowUp.ShouldNotifyFiler(5, 9, true, assigneeId: 2, associatedIds: [3]));

    [Fact]
    public void UnknownFilerIsNotNotified() =>
        Assert.False(ReportFollowUp.ShouldNotifyFiler(null, 9, false, 2, []));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 2, 50)]
    [InlineData(3, 3, 100)]
    [InlineData(1, 3, 33)]
    public void Percent_RoundsDownAndHandlesNoItems(int done, int total, int expected) =>
        Assert.Equal(expected, ReportFollowUp.Percent(done, total));
}
