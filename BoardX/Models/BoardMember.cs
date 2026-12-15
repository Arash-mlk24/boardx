namespace BoardX.Models;

// Stored as a number: new levels are appended, never reordered.
public enum BoardLevel
{
    Viewer,
    Contributor,
    Manager
}

public class BoardMember
{
    public int BoardId { get; set; }
    public Board Board { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public BoardLevel Level { get; set; } = BoardLevel.Contributor;
}
