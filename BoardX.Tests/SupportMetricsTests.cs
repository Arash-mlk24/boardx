using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class SupportMetricsTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    private static SupportRow Row(int id, KanbanTaskStatus status, double daysOld, double? daysToDone = null, KanbanTaskPriority priority = KanbanTaskPriority.Medium)
    {
        var created = Now.AddDays(-daysOld);
        return new SupportRow(id, $"BX-{id}", $"Report {id}", priority, status, created, daysToDone is { } d ? created.AddDays(d) : null);
    }

    [Fact]
    public void Open_ExcludesDoneAndCountsReviewAsOpen()
    {
        var s = SupportMetrics.Build([Row(1, KanbanTaskStatus.Discovery, 1), Row(2, KanbanTaskStatus.Review, 2), Row(3, KanbanTaskStatus.Done, 5, 1)], Now, 8);
        Assert.Equal(2, s.Open);
        Assert.Equal(1, s.Waiting);
        Assert.Equal(1, s.InReview);
        Assert.Equal(0, s.Active);
    }

    [Fact]
    public void Ages_FallIntoBuckets()
    {
        var rows = new[] { 0, 2, 3, 7, 8, 14, 15, 40 }.Select((d, i) => Row(i + 1, KanbanTaskStatus.ToDo, d)).ToList();
        var s = SupportMetrics.Build(rows, Now, 8);
        Assert.Equal([2, 2, 2, 2], s.Ages.Select(b => b.Count));
        Assert.Equal(40, s.OldestDays);
    }

    [Fact]
    public void Statuses_ListOnlyListsSupportReportsUse_WithZeroes()
    {
        var s = SupportMetrics.Build([Row(1, KanbanTaskStatus.InProgress, 1)], Now, 8);
        Assert.DoesNotContain(s.Statuses, c => c.Status == KanbanTaskStatus.Done);
        Assert.Equal(1, s.Statuses.Single(c => c.Status == KanbanTaskStatus.InProgress).Count);
        Assert.Equal(0, s.Statuses.Single(c => c.Status == KanbanTaskStatus.Discovery).Count);
    }

    [Fact]
    public void TimeToDone_MedianAndWithinAWeek()
    {
        var rows = new[] { Row(1, KanbanTaskStatus.Done, 20, 1), Row(2, KanbanTaskStatus.Done, 20, 3), Row(3, KanbanTaskStatus.Done, 30, 10) };
        var s = SupportMetrics.Build(rows, Now, 12);
        Assert.Equal(3, s.DoneInRange);
        Assert.Equal(3, s.MedianDaysToDone!.Value, 3);
        Assert.Equal(66, s.WithinAWeekPercent);
    }

    [Fact]
    public void Done_OutsideTheRangeIsNotCounted()
    {
        var s = SupportMetrics.Build([Row(1, KanbanTaskStatus.Done, 60, 1)], Now, 4);
        Assert.Equal(0, s.DoneInRange);
        Assert.Null(s.MedianDaysToDone);
        Assert.Null(s.WithinAWeekPercent);
    }

    [Fact]
    public void Weeks_CountOpenedAndDonePerWindow()
    {
        var rows = new[] { Row(1, KanbanTaskStatus.Done, 3, 1), Row(2, KanbanTaskStatus.ToDo, 9), Row(3, KanbanTaskStatus.ToDo, 100) };
        var s = SupportMetrics.Build(rows, Now, 4);
        Assert.Equal(4, s.Weeks.Count);
        Assert.Equal(2, s.OpenedInRange);
        Assert.Equal(1, s.Weeks[^1].Opened);
        Assert.Equal(1, s.Weeks[^1].Done);
        Assert.Equal(1, s.Weeks[^2].Opened);
        Assert.True(s.Weeks[0].Start < s.Weeks[^1].Start);
    }

    [Fact]
    public void Oldest_ListsOpenReportsLongestWaitingFirst_AtMostTen()
    {
        var rows = Enumerable.Range(1, 15).Select(i => Row(i, KanbanTaskStatus.ToDo, i)).Append(Row(99, KanbanTaskStatus.Done, 500, 1)).ToList();
        var s = SupportMetrics.Build(rows, Now, 8);
        Assert.Equal(10, s.Oldest.Count);
        Assert.Equal(15, s.Oldest[0].Id);
        Assert.DoesNotContain(s.Oldest, r => r.Id == 99);
    }

    [Fact]
    public void Empty_IsAllZeroes()
    {
        var s = SupportMetrics.Build([], Now, 8);
        Assert.Equal(0, s.Open);
        Assert.Equal(0, s.OldestDays);
        Assert.Null(s.MedianDaysToDone);
        Assert.Equal(8, s.Weeks.Count);
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(12, 12)]
    [InlineData(7, 8)]
    public void ClampWeeks_FallsBackToEight(int input, int expected) => Assert.Equal(expected, SupportMetrics.ClampWeeks(input));
}
