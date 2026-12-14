namespace BoardX.Models;

// A named set of board filters kept per user; the filters are stored as JSON (see BoardFilter).
public class SavedView
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Filters { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
