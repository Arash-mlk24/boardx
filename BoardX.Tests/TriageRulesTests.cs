using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class TriageRulesTests
{
    [Theory]
    [InlineData(WorkItemType.Support, KanbanTaskStatus.Discovery, 0, true)]
    [InlineData(WorkItemType.Support, KanbanTaskStatus.ToDo, 0, true)]
    [InlineData(WorkItemType.Support, KanbanTaskStatus.InProgress, 0, false)]
    [InlineData(WorkItemType.Support, KanbanTaskStatus.Done, 0, false)]
    [InlineData(WorkItemType.Support, KanbanTaskStatus.Discovery, 1, false)]
    [InlineData(WorkItemType.Product, KanbanTaskStatus.Discovery, 0, false)]
    [InlineData(WorkItemType.Business, KanbanTaskStatus.Discovery, 0, false)]
    public void NeedsTriage_OnlyUnstartedChildlessReports(WorkItemType type, KanbanTaskStatus status, int children, bool expected) =>
        Assert.Equal(expected, TriageRules.NeedsTriage(type, status, children));

    [Fact]
    public void ProductDescription_PutsTheReportUnderProblemAndKeepsTheTemplate()
    {
        var text = TriageRules.ProductDescription("BX-7", "## What happened\nIt crashes\n\n## Impact\nAll users\n");
        Assert.Contains("## Problem\n\nReported in BX-7.", text);
        Assert.Contains("### What happened\nIt crashes", text);
        Assert.Contains("### Impact", text);
        Assert.Contains("## User story", text);
        Assert.Contains("## Acceptance criteria", text);
        Assert.DoesNotContain("\n## What happened", text);
    }

    [Fact]
    public void ProductDescription_HandlesAnEmptyReport() =>
        Assert.Contains("## Problem\n\nReported in BX-1.", TriageRules.ProductDescription("BX-1", ""));

    [Theory]
    [InlineData("2026-12-14 08:00", "2026-12-14 23:00", 0)]
    [InlineData("2026-12-13 23:00", "2026-12-14 01:00", 1)]
    [InlineData("2026-12-01 10:00", "2026-12-14 10:00", 13)]
    [InlineData("2026-12-20 10:00", "2026-12-14 10:00", 0)]
    public void AgeInDays_CountsCalendarDays(string created, string now, int expected) =>
        Assert.Equal(expected, TriageRules.AgeInDays(DateTime.Parse(created), DateTime.Parse(now)));

    [Fact]
    public void Order_PutsHighPriorityFirstThenOldest()
    {
        var items = new[]
        {
            (Name: "newLow", P: KanbanTaskPriority.Low, At: new DateTime(2026, 12, 10)),
            (Name: "oldMed", P: KanbanTaskPriority.Medium, At: new DateTime(2026, 12, 1)),
            (Name: "newHigh", P: KanbanTaskPriority.High, At: new DateTime(2026, 12, 12)),
            (Name: "oldHigh", P: KanbanTaskPriority.High, At: new DateTime(2026, 12, 2))
        };
        var ordered = TriageRules.Order(items, i => i.P, i => i.At).Select(i => i.Name);
        Assert.Equal(["oldHigh", "newHigh", "oldMed", "newLow"], ordered);
    }

    [Fact]
    public void Summary_KeepsTheReportersWordsWithoutHeadings()
    {
        var text = TriageRules.Summary("## What happened\nExport does nothing\n\n## Steps to reproduce\n\n## Impact\nBlocks finance\n");
        Assert.Equal("Export does nothing Blocks finance", text);
    }

    [Fact]
    public void Summary_IsEmptyForAnUntouchedTemplateAndCutsLongText()
    {
        Assert.Equal("", TriageRules.Summary("## What happened\n\n\n## Impact\n\n"));
        var cut = TriageRules.Summary(new string('a', 500), 50);
        Assert.Equal(51, cut.Length);
        Assert.EndsWith("…", cut);
    }
}
