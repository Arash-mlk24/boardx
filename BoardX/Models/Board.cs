namespace BoardX.Models;

public class Board
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public int NextNumber { get; set; } = 1;

    // Soft per-column limits, e.g. "InProgress=3;Review=2"; parsed by SprintRules.ParseWipLimits.
    public string WipLimits { get; set; } = string.Empty;

    // GitLab/HamGit webhook: the secret is stored encrypted (EncryptionService); empty = not connected.
    public string GitLabSecret { get; set; } = string.Empty;

    public ICollection<KanbanTask> Tasks { get; set; } = [];
    public ICollection<Sprint> Sprints { get; set; } = [];
}
