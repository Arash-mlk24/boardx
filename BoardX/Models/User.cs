namespace BoardX.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Member;
    public bool IsBootstrapAdmin { get; set; }

    // Null means "use the server default" (BOARDX_DEFAULT_LANGUAGE / BOARDX_DEFAULT_CALENDAR).
    public string? Language { get; set; }
    public CalendarType? Calendar { get; set; }
    public string Theme { get; set; } = "dark";

    public bool HasSeenTour { get; set; }

    // When the user last opened My work; drives "changed since your last visit".
    public DateTime? LastSeenMyWorkAt { get; set; }

    public ICollection<KanbanTask> Tasks { get; set; } = [];
}
