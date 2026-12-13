namespace BoardX.Models;

public class Board
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public int NextNumber { get; set; } = 1;

    public ICollection<KanbanTask> Tasks { get; set; } = [];
}
