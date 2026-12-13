namespace BoardX.Models;

public class Sprint
{
    public int Id { get; set; }
    public int BoardId { get; set; }
    public Board Board { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Goal { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public SprintState State { get; set; } = SprintState.Planned;

    // Taken when the sprint closes, before unfinished items move on, so reports stay fixed.
    public int? CommittedPoints { get; set; }
    public int? FinishedPoints { get; set; }
    public DateTime? ClosedAt { get; set; }

    public ICollection<KanbanTask> Tasks { get; set; } = [];
}

public enum SprintState
{
    Planned,
    Active,
    Closed
}
