namespace BoardX.Models;

public class TaskActivity
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public KanbanTask Task { get; set; } = null!;

    // Null when the change was made automatically (status roll-up).
    public int? UserId { get; set; }
    public User? User { get; set; }

    public string Kind { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class ActivityKinds
{
    public const string Created = "Created";
    public const string Status = "Status";
    public const string Title = "Title";
    public const string Assignee = "Assignee";
    public const string Parent = "Parent";
    public const string Type = "Type";
    public const string Board = "Board";
    public const string Comment = "Comment";
    public const string Sprint = "Sprint";
    public const string Estimate = "Estimate";
    public const string Labels = "Labels";
    public const string BlockedBy = "BlockedBy";
    public const string MergeRequest = "MergeRequest";
    public const string Attachment = "Attachment";
    public const string Priority = "Priority";
}
