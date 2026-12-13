using BoardX.Helpers;

namespace BoardX.Models;

public class KanbanTask
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public KanbanTaskStatus Status { get; set; } = KanbanTaskStatus.ToDo;
    public KanbanTaskPriority Priority { get; set; } = KanbanTaskPriority.Medium;
    public int DisplayOrder { get; set; }
    public DateTime? EstimatedDeliveryDate { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public ICollection<User> AssociatedUsers { get; set; } = [];

    public bool IsPrivate { get; set; }
    public int? OwnerId { get; set; }
    public User? Owner { get; set; }
    public ICollection<TaskShare> Shares { get; set; } = [];

    public bool CanView(int userId) =>
        !IsPrivate || OwnerId == userId || Shares.Any(s => s.UserId == userId);

    public bool CanEdit(int userId) =>
        !IsPrivate || OwnerId == userId || Shares.Any(s => s.UserId == userId && s.Permission == TaskPermission.Edit);

    public bool CanManage(int userId) => !IsPrivate || OwnerId == userId;

    // Role-aware checks: the item's sharing rules and what the user's role allows for this type must both hold.
    public bool CanView(int userId, UserRole role) => CanView(userId) && RoleAccess.Can(role, ItemAction.View, Type);

    public bool CanEdit(int userId, UserRole role) => CanEdit(userId) && RoleAccess.Can(role, ItemAction.Edit, Type);

    public bool CanDelete(int userId, UserRole role) => CanManage(userId) && RoleAccess.Can(role, ItemAction.Delete, Type);

    public ICollection<Document> Documents { get; set; } = [];

    public int BoardId { get; set; }
    public Board Board { get; set; } = null!;
    public int Number { get; set; }

    public WorkItemType Type { get; set; } = WorkItemType.Technical;
    public int? ParentId { get; set; }
    public KanbanTask? Parent { get; set; }
    public ICollection<KanbanTask> Children { get; set; } = [];

    public Discipline? Discipline { get; set; }
    public bool IsBug { get; set; }

    public bool StatusSetByRollup { get; set; }

    // Null sprint = backlog. Estimate is optional story points on the fixed scale in SprintRules.Points.
    public int? SprintId { get; set; }
    public Sprint? Sprint { get; set; }
    public int? Estimate { get; set; }

    public ICollection<Label> Labels { get; set; } = [];

    // Items this one waits for; it counts as blocked while any of them is not Done.
    public ICollection<KanbanTask> BlockedBy { get; set; } = [];
    public ICollection<KanbanTask> Blocking { get; set; } = [];
    public bool IsBlocked => BlockedBy.Any(b => b.Status != KanbanTaskStatus.Done);

    public ICollection<MergeRequestLink> MergeRequests { get; set; } = [];

    public ICollection<TaskActivity> Activities { get; set; } = [];
    public ICollection<TaskComment> Comments { get; set; } = [];
    public ICollection<WorkLog> WorkLogs { get; set; } = [];
    public ICollection<Attachment> Attachments { get; set; } = [];

    public string Key => Board is null ? $"#{Number}" : $"{Board.KeyPrefix}-{Number}";
}
