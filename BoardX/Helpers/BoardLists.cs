using BoardX.Models;

namespace BoardX.Helpers;

public enum ListStage
{
    NotStarted,
    Active,
    Review,
    Done
}

// The board's lists in display order, which types use each, and the stage each one counts as for roll-up.
public static class BoardLists
{
    public static readonly KanbanTaskStatus[] All =
    [
        KanbanTaskStatus.Discovery,
        KanbanTaskStatus.ToDo,
        KanbanTaskStatus.InProgress,
        KanbanTaskStatus.Review,
        KanbanTaskStatus.Testing,
        KanbanTaskStatus.Done
    ];

    public static bool Supports(KanbanTaskStatus status, WorkItemType type) => status switch
    {
        KanbanTaskStatus.Discovery => type is not WorkItemType.Technical,
        KanbanTaskStatus.Testing => type is WorkItemType.Product or WorkItemType.Technical,
        _ => true
    };

    public static IReadOnlyList<KanbanTaskStatus> For(WorkItemType type) => All.Where(s => Supports(s, type)).ToList();

    // No types means no filter: every list.
    public static IReadOnlyList<KanbanTaskStatus> For(IReadOnlyCollection<WorkItemType> types) =>
        types.Count == 0 ? All : All.Where(s => types.Any(t => Supports(s, t))).ToList();

    public static int IndexOf(KanbanTaskStatus status) => Array.IndexOf(All, status);

    public static ListStage StageOf(KanbanTaskStatus status) => status switch
    {
        KanbanTaskStatus.Discovery or KanbanTaskStatus.ToDo => ListStage.NotStarted,
        KanbanTaskStatus.InProgress or KanbanTaskStatus.Testing => ListStage.Active,
        KanbanTaskStatus.Review => ListStage.Review,
        _ => ListStage.Done
    };

    // Where a new item of this type starts: scoping work happens before it is ready to pick up.
    public static KanbanTaskStatus StartFor(WorkItemType type) =>
        type == WorkItemType.Technical ? KanbanTaskStatus.ToDo : KanbanTaskStatus.Discovery;

    // The list an item of this type should sit in when its current one doesn't apply to it:
    // the first list of the same stage, otherwise the closest earlier one.
    public static KanbanTaskStatus Nearest(KanbanTaskStatus status, WorkItemType type)
    {
        if (Supports(status, type)) return status;
        var lists = For(type);
        var stage = StageOf(status);
        return lists.Cast<KanbanTaskStatus?>().FirstOrDefault(s => StageOf(s!.Value) == stage)
               ?? lists.LastOrDefault(s => IndexOf(s) < IndexOf(status), KanbanTaskStatus.ToDo);
    }
}
