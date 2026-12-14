namespace BoardX.Models;

// Names are copied in and there are no foreign keys, so the history reads the same after a user is renamed or deleted.
public class UserAuditEntry
{
    public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;

    // Null for changes made by the system (the first admin created or reset from environment variables).
    public int? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;

    public int? TargetId { get; set; }
    public string TargetName { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;
    public UserRole? OldRole { get; set; }
    public UserRole? NewRole { get; set; }
}

public static class UserAuditKinds
{
    public const string Created = "Created";
    public const string RoleChanged = "RoleChanged";
    public const string Deleted = "Deleted";
    public const string Restored = "Restored";
}
