using BoardX.Models;

namespace BoardX.Helpers;

public static class StatusRollup
{
    // Returns the parent's new status, or null to leave it unchanged. Children count by stage, so
    // lists that only some types use (Discovery, Testing) roll up like the list they sit next to.
    public static KanbanTaskStatus? Compute(WorkItemType parentType, KanbanTaskStatus parentStatus,
        IReadOnlyCollection<KanbanTaskStatus> children)
    {
        if (children.Count == 0) return null;

        var stages = children.Select(BoardLists.StageOf).ToList();
        KanbanTaskStatus target;
        if (stages.All(s => s == ListStage.Done))
        {
            // Business, Support and Product items stop at Review so a person confirms the acceptance criteria;
            // a person who already moved it to Done keeps it there.
            target = parentStatus == KanbanTaskStatus.Done || parentType == WorkItemType.Technical
                ? KanbanTaskStatus.Done
                : KanbanTaskStatus.Review;
        }
        else if (stages.All(s => s is ListStage.Review or ListStage.Done))
        {
            target = KanbanTaskStatus.Review;
        }
        else if (stages.Any(s => s != ListStage.NotStarted))
        {
            target = KanbanTaskStatus.InProgress;
        }
        else
        {
            // Nothing started: leave the parent where people put it, unless it was marked finished.
            target = BoardLists.StageOf(parentStatus) is ListStage.Review or ListStage.Done
                ? KanbanTaskStatus.InProgress
                : parentStatus;
        }

        // A parent a person already moved on to Testing is not pulled back by its children.
        if (parentStatus == KanbanTaskStatus.Testing && target is KanbanTaskStatus.Review or KanbanTaskStatus.InProgress) return null;

        return target == parentStatus ? null : target;
    }

    public static IReadOnlyList<WorkItemType> ParentTypesFor(WorkItemType type) => type switch
    {
        WorkItemType.Product => [WorkItemType.Business, WorkItemType.Support],
        WorkItemType.Technical => [WorkItemType.Product],
        _ => []
    };

    public static WorkItemType? ChildTypeFor(WorkItemType type) => type switch
    {
        WorkItemType.Business or WorkItemType.Support => WorkItemType.Product,
        WorkItemType.Product => WorkItemType.Technical,
        _ => null
    };
}
