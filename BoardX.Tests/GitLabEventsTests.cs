using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class GitLabEventsTests
{
    private const string MergeRequestJson = """
        {"object_kind":"merge_request","object_attributes":{"iid":7,"title":"Avatar upload (BX-6)","description":"Also fixes app-3",
         "source_branch":"feature/bx-12-avatars","state":"opened","draft":false,"url":"https://hamgit.ir/team/app/-/merge_requests/7"}}
        """;

    [Fact]
    public void Parse_ReadsMergeRequest()
    {
        var ev = GitLabEvents.Parse("Merge Request Hook", MergeRequestJson)!;
        Assert.Equal(GitLabEventKind.MergeRequest, ev.Kind);
        Assert.Equal("opened", ev.State);
        Assert.Equal("feature/bx-12-avatars", ev.SourceBranch);
        Assert.EndsWith("/merge_requests/7", ev.Url);
    }

    [Fact]
    public void Parse_ReadsPipelineWithItsMergeRequest()
    {
        var json = """{"object_attributes":{"ref":"feature/bx-12","status":"failed"},"merge_request":{"url":"https://x/mr/7","title":"T"}}""";
        var ev = GitLabEvents.Parse("Pipeline Hook", json)!;
        Assert.Equal(GitLabEventKind.Pipeline, ev.Kind);
        Assert.Equal("failed", ev.PipelineStatus);
        Assert.Equal("https://x/mr/7", ev.Url);
    }

    [Theory]
    [InlineData("Push Hook", MergeRequestJson)]
    [InlineData("Merge Request Hook", "not json")]
    [InlineData("Merge Request Hook", "{}")]
    public void Parse_IgnoresOtherEventsAndJunk(string header, string json) =>
        Assert.Null(GitLabEvents.Parse(header, json));

    [Fact]
    public void FindKeys_MatchesKnownPrefixesInAnyCase()
    {
        var ev = GitLabEvents.Parse("Merge Request Hook", MergeRequestJson)!;
        var keys = GitLabEvents.FindKeys(ev.SearchText, ["BX", "APP"]);
        Assert.Equal([("BX", 6), ("BX", 12), ("APP", 3)], keys.OrderBy(k => k.Prefix == "APP").ThenBy(k => k.Number));
    }

    [Fact]
    public void FindKeys_SkipsUnknownPrefixesAndLongerWords() =>
        Assert.Empty(GitLabEvents.FindKeys("UTF-8 and ISO-8601 and XBX-4", ["BX"]));

    [Theory]
    [InlineData("opened", false, KanbanTaskStatus.ToDo, KanbanTaskStatus.Review)]
    [InlineData("opened", true, KanbanTaskStatus.ToDo, KanbanTaskStatus.InProgress)]
    [InlineData("merged", false, KanbanTaskStatus.Review, KanbanTaskStatus.Done)]
    [InlineData("opened", false, KanbanTaskStatus.Done, null)]
    [InlineData("opened", true, KanbanTaskStatus.Review, null)]
    [InlineData("closed", false, KanbanTaskStatus.InProgress, null)]
    public void TargetStatus_OnlyMovesForward(string state, bool draft, KanbanTaskStatus current, KanbanTaskStatus? expected)
    {
        var ev = new GitLabEvent(GitLabEventKind.MergeRequest, "u", "t", "b", state, draft, null, "");
        Assert.Equal(expected, GitLabEvents.TargetStatus(ev, current));
    }
}
