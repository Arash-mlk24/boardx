using BoardX.Models;

namespace BoardX.Helpers;

public enum BulkKind
{
    Status,
    Assignee,
    Priority,
    Sprint,
    AddLabel
}

public static class BulkRules
{
    public const int MaxItems = 100;

    // Why an item can't take the change, as an English translation key, or null when it can.
    // value: the status/priority number, the user/label id, or the sprint id (0 = back to the backlog).
    public static string? SkipReason(BulkKind kind, int value, WorkItemType type, bool isPrivate, bool hasChildren, int itemBoardId, int? sprintBoardId)
    {
        switch (kind)
        {
            case BulkKind.Status:
                return BoardLists.Supports((KanbanTaskStatus)value, type) ? null : "This list doesn't apply to this kind of item.";
            case BulkKind.Assignee:
                return isPrivate ? "Private items stay with their owner." : null;
            case BulkKind.Sprint:
                if (value == 0) return null;
                if (!SprintRules.CanBeInSprint(type, hasChildren)) return "Only technical tasks and product items without children go into a sprint.";
                return sprintBoardId == itemBoardId ? null : "The sprint belongs to another board.";
            default:
                return null;
        }
    }

    public static string Summary(int updated, int skipped) => (updated, skipped) switch
    {
        (0, 0) => "Nothing needed changing.",
        (_, 0) => "Updated {0} item(s).",
        (0, _) => "Nothing was changed. {1} item(s) skipped.",
        _ => "Updated {0} item(s). {1} skipped."
    };
}
