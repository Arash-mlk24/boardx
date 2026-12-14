using BoardX.Models;

namespace BoardX.Helpers;

public static class ReportFollowUp
{
    public static bool IsFinishStatus(KanbanTaskStatus status) => status is KanbanTaskStatus.Review or KanbanTaskStatus.Done;

    // The person who filed a report hears when it reaches Review or Done, unless they made the change themselves.
    // A person moving the card is already told through the normal status email when the filer is also the assignee
    // or an associated user; only the automatic roll-up bypasses that email.
    public static bool ShouldNotifyFiler(int? filerId, int? actorId, bool movedByPerson, int assigneeId, IEnumerable<int> associatedIds)
    {
        if (filerId is not { } filer || filer == actorId) return false;
        return !(movedByPerson && (filer == assigneeId || associatedIds.Contains(filer)));
    }

    public static int Percent(int done, int total) => total <= 0 ? 0 : Math.Clamp(done * 100 / total, 0, 100);
}
