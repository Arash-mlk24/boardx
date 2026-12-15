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

    // Preselected when people are added to the board, so adding a team takes one click.
    public BoardLevel DefaultLevel { get; set; } = BoardLevel.Contributor;

    // New user accounts are added to the board at DefaultLevel.
    public bool AutoJoinNewUsers { get; set; }

    public ICollection<KanbanTask> Tasks { get; set; } = [];
    public ICollection<Sprint> Sprints { get; set; } = [];
    public ICollection<BoardMember> Members { get; set; } = [];
}
