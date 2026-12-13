namespace BoardX.Models;

// A GitLab merge request that mentions an item's key, recorded from webhooks.
public class MergeRequestLink
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public KanbanTask Task { get; set; } = null!;

    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string SourceBranch { get; set; } = string.Empty;
    // opened, merged, closed (GitLab's own words).
    public string State { get; set; } = "opened";
    // success, failed, running... from pipeline events; null until one arrives.
    public string? PipelineStatus { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
