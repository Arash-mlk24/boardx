namespace BoardX.Models;

public class TaskComment
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public KanbanTask? Task { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    // Markdown; always render through MarkdownHelper.
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; set; }

    public ICollection<Attachment> Attachments { get; set; } = [];
}
