using System.Text.Json;
using System.Text.RegularExpressions;
using BoardX.Models;

namespace BoardX.Helpers;

public enum GitLabEventKind { MergeRequest, Pipeline }

// The parts of a GitLab merge request or pipeline webhook BoardX uses. Works the same for gitlab.com,
// self-hosted GitLab and HamGit, which all send GitLab's standard payloads.
public record GitLabEvent(
    GitLabEventKind Kind,
    string Url,
    string Title,
    string SourceBranch,
    string State,
    bool Draft,
    string? PipelineStatus,
    string SearchText);

public static partial class GitLabEvents
{
    public static GitLabEvent? Parse(string? eventHeader, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("object_attributes", out var attrs)) return null;

            if (eventHeader == "Merge Request Hook")
            {
                var title = Str(attrs, "title");
                var branch = Str(attrs, "source_branch");
                var draft = Bool(attrs, "draft") || Bool(attrs, "work_in_progress");
                return new GitLabEvent(GitLabEventKind.MergeRequest, Str(attrs, "url"), title, branch,
                    Str(attrs, "state"), draft, null, $"{title}\n{branch}\n{Str(attrs, "description")}");
            }

            if (eventHeader == "Pipeline Hook")
            {
                var mr = root.TryGetProperty("merge_request", out var m) && m.ValueKind == JsonValueKind.Object ? m : default;
                var url = mr.ValueKind == JsonValueKind.Object ? Str(mr, "url") : "";
                var title = mr.ValueKind == JsonValueKind.Object ? Str(mr, "title") : "";
                var branch = Str(attrs, "ref");
                return new GitLabEvent(GitLabEventKind.Pipeline, url, title, branch, "", false, Str(attrs, "status"), $"{title}\n{branch}");
            }
        }
        catch (JsonException)
        {
        }
        return null;
    }

    [GeneratedRegex(@"(?<![A-Za-z0-9])([A-Za-z][A-Za-z0-9]{0,5})-(\d{1,7})(?![0-9])")]
    private static partial Regex KeyPattern();

    // Keys such as BX-42 or bx-42 (branch names are often lower case) whose prefix is a known board's.
    public static List<(string Prefix, int Number)> FindKeys(string text, IEnumerable<string> prefixes)
    {
        var known = prefixes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return KeyPattern().Matches(text)
            .Select(m => (Prefix: m.Groups[1].Value.ToUpperInvariant(), Number: int.Parse(m.Groups[2].Value)))
            .Where(k => known.Contains(k.Prefix))
            .Distinct()
            .ToList();
    }

    // Statuses only move forward: an open MR means review (a draft means work started), a merge means done.
    public static KanbanTaskStatus? TargetStatus(GitLabEvent ev, KanbanTaskStatus current)
    {
        if (ev.Kind != GitLabEventKind.MergeRequest) return null;
        KanbanTaskStatus? target = ev.State switch
        {
            "merged" => KanbanTaskStatus.Done,
            "opened" when ev.Draft => KanbanTaskStatus.InProgress,
            "opened" => KanbanTaskStatus.Review,
            _ => null
        };
        return target is { } t && BoardLists.IndexOf(t) > BoardLists.IndexOf(current) ? t : null;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
