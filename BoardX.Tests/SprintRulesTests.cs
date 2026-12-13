using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class SprintRulesTests
{
    [Theory]
    [InlineData(WorkItemType.Technical, false, true)]
    [InlineData(WorkItemType.Technical, true, true)]
    [InlineData(WorkItemType.Product, false, true)]
    [InlineData(WorkItemType.Product, true, false)]
    [InlineData(WorkItemType.Business, false, false)]
    public void Only_leaf_work_goes_into_a_sprint(WorkItemType type, bool hasChildren, bool expected) =>
        Assert.Equal(expected, SprintRules.CanBeInSprint(type, hasChildren));

    [Theory]
    [InlineData(null, true)]
    [InlineData(5, true)]
    [InlineData(4, false)]
    [InlineData(13, false)]
    public void Estimates_use_the_fixed_scale(int? estimate, bool valid) =>
        Assert.Equal(valid, SprintRules.IsValidEstimate(estimate));

    [Fact]
    public void Points_sum_ignores_unestimated_and_counts_done_for_finished()
    {
        List<KanbanTask> tasks =
        [
            new() { Estimate = 3, Status = KanbanTaskStatus.Done },
            new() { Estimate = 5, Status = KanbanTaskStatus.InProgress },
            new() { Estimate = null, Status = KanbanTaskStatus.Done }
        ];
        Assert.Equal(8, SprintRules.SumPoints(tasks));
        Assert.Equal(3, SprintRules.FinishedPoints(tasks));
    }

    [Fact]
    public void Next_sprint_starts_after_the_latest_one()
    {
        var (start, end) = SprintRules.DefaultDates(new DateTime(2026, 12, 13), new DateTime(2026, 12, 20));
        Assert.Equal(new DateTime(2026, 12, 21), start);
        Assert.Equal(new DateTime(2027, 1, 3), end);
    }

    [Fact]
    public void First_sprint_starts_today_for_two_weeks()
    {
        var (start, end) = SprintRules.DefaultDates(new DateTime(2026, 12, 13), null);
        Assert.Equal(new DateTime(2026, 12, 13), start);
        Assert.Equal(new DateTime(2026, 12, 26), end);
    }

    [Fact]
    public void Days_left_counts_today_and_never_goes_negative()
    {
        Assert.Equal(1, SprintRules.DaysLeft(new DateTime(2026, 12, 13), new DateTime(2026, 12, 13)));
        Assert.Equal(0, SprintRules.DaysLeft(new DateTime(2026, 12, 20), new DateTime(2026, 12, 13)));
    }

    [Fact]
    public void Wip_limits_round_trip_and_skip_bad_entries()
    {
        var limits = SprintRules.ParseWipLimits("InProgress=3; Review=2; Nope=4; Done=0; ToDo=x");
        Assert.Equal(2, limits.Count);
        Assert.Equal(3, limits[KanbanTaskStatus.InProgress]);
        Assert.Equal("InProgress=3;Review=2", SprintRules.FormatWipLimits(limits));
    }
}
