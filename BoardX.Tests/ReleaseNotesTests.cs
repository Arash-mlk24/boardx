using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class ReleaseNotesTests
{
    private static readonly DateTime T = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private static ReleaseEntry E(int n, WorkItemType type, bool bug = false, int day = 0, string? title = null) =>
        new(n, $"BX-{n}", title ?? $"Item {n}", type, bug, T.AddDays(day));

    [Fact]
    public void Sections_GroupProductFeaturesFixesAndTechnical()
    {
        var sections = ReleaseNotes.Sections([E(1, WorkItemType.Product), E(2, WorkItemType.Product, bug: true), E(3, WorkItemType.Technical)], includeTechnical: true);
        Assert.Equal([ReleaseNotes.NewAndImproved, ReleaseNotes.Fixes, ReleaseNotes.UnderTheHood], sections.Select(s => s.Title));
    }

    [Fact]
    public void Sections_LeaveOutTechnicalUnlessAsked()
    {
        var sections = ReleaseNotes.Sections([E(1, WorkItemType.Product), E(3, WorkItemType.Technical)], includeTechnical: false);
        Assert.Single(sections);
        Assert.DoesNotContain(sections.SelectMany(s => s.Entries), e => e.Type == WorkItemType.Technical);
    }

    [Fact]
    public void Sections_NeverListBusinessOrSupportItems()
    {
        var sections = ReleaseNotes.Sections([E(1, WorkItemType.Business), E(2, WorkItemType.Support)], includeTechnical: true);
        Assert.Empty(sections);
    }

    [Fact]
    public void Sections_SkipEmptyGroupsAndOrderByFinishDate()
    {
        var sections = ReleaseNotes.Sections([E(5, WorkItemType.Product, day: 3), E(6, WorkItemType.Product, day: 1)], includeTechnical: false);
        Assert.Equal([6, 5], sections.Single().Entries.Select(e => e.Id));
    }

    [Fact]
    public void ToMarkdown_WritesHeadingSectionsAndKeys()
    {
        var sections = ReleaseNotes.Sections([E(1, WorkItemType.Product, title: "Profile page"), E(2, WorkItemType.Product, bug: true, title: "Login crash")], false);
        var md = ReleaseNotes.ToMarkdown("Release notes: today", sections, showKeys: true, k => k);
        Assert.Equal("# Release notes: today\n\n## New and improved\n\n- Profile page (BX-1)\n\n## Fixes\n\n- Login crash (BX-2)\n", md);
    }

    [Fact]
    public void ToMarkdown_CanHideKeys_AndTranslatesSectionTitles()
    {
        var sections = ReleaseNotes.Sections([E(1, WorkItemType.Product, title: "A")], false);
        var md = ReleaseNotes.ToMarkdown("H", sections, showKeys: false, k => "T:" + k);
        Assert.Contains("## T:New and improved", md);
        Assert.DoesNotContain("BX-1", md);
    }

    [Theory]
    [InlineData("Plain title", "Plain title")]
    [InlineData("Use *bold* and _it_", "Use \\*bold\\* and \\_it\\_")]
    [InlineData("[link](x) <b>", "\\[link\\](x) \\<b\\>")]
    [InlineData("  spaced\n out  ", "spaced out")]
    [InlineData("- not a list", "\\- not a list")]
    public void Escape_KeepsTitlesPlain(string input, string expected) => Assert.Equal(expected, ReleaseNotes.Escape(input));

    [Fact]
    public void CanAppear_OnlyProductAndTechnical()
    {
        Assert.True(ReleaseNotes.CanAppear(WorkItemType.Product));
        Assert.True(ReleaseNotes.CanAppear(WorkItemType.Technical));
        Assert.False(ReleaseNotes.CanAppear(WorkItemType.Business));
        Assert.False(ReleaseNotes.CanAppear(WorkItemType.Support));
    }
}
