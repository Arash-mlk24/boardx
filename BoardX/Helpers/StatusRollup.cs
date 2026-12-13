using BoardX.Models;

namespace BoardX.Helpers;

public static class StatusRollup
{
    // Returns the parent's new status, or null to leave it unchanged.
    public static KanbanTaskStatus? Compute(WorkItemType parentType, KanbanTaskStatus parentStatus,
        IReadOnlyCollection<KanbanTaskStatus> children)
    {
        if (children.Count == 0) return null;

        KanbanTaskStatus target;
        if (children.All(s => s == KanbanTaskStatus.Done))
        {
            // Business and Product items stop at Review so a person confirms the acceptance criteria;
            // a person who already moved it to Done keeps it there.
            target = parentStatus == KanbanTaskStatus.Done || parentType == WorkItemType.Technical
                ? KanbanTaskStatus.Done
                : KanbanTaskStatus.Review;
        }
        else if (children.All(s => s is KanbanTaskStatus.Review or KanbanTaskStatus.Done))
        {
            target = KanbanTaskStatus.Review;
        }
        else if (children.Any(s => s != KanbanTaskStatus.ToDo))
        {
            target = KanbanTaskStatus.InProgress;
        }
        else
        {
            // Nothing started: leave the parent where people put it, unless it was marked finished.
            target = parentStatus is KanbanTaskStatus.Done or KanbanTaskStatus.Review
                ? KanbanTaskStatus.InProgress
                : parentStatus;
        }

        return target == parentStatus ? null : target;
    }

    public static WorkItemType? ParentTypeFor(WorkItemType type) => type switch
    {
        WorkItemType.Product => WorkItemType.Business,
        WorkItemType.Technical => WorkItemType.Product,
        _ => null
    };

    public static WorkItemType? ChildTypeFor(WorkItemType type) => type switch
    {
        WorkItemType.Business => WorkItemType.Product,
        WorkItemType.Product => WorkItemType.Technical,
        _ => null
    };
}
