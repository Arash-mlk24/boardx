namespace BoardX.Models;

public class WorkLog
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public KanbanTask? Task { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    // Wall-clock times as the person entered them (no time zone), on one day; StartedAt < EndedAt.
    public DateTime StartedAt { get; set; }
    public DateTime EndedAt { get; set; }

    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
