namespace BoardX.Models;

public enum TaskPermission
{
    View,
    Edit
}

public class TaskShare
{
    public int TaskId { get; set; }
    public KanbanTask Task { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public TaskPermission Permission { get; set; } = TaskPermission.View;
}
