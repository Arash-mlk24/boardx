using BoardX.Models;

namespace BoardX.Helpers;

public static class BoardMemberRules
{
    // A board that only a product manager runs must keep a manager, or nobody but an admin could change it again.
    public static string? LastManagerError(bool actorIsAdmin, BoardLevel currentLevel, BoardLevel? newLevel, int otherManagers)
    {
        if (actorIsAdmin || currentLevel != BoardLevel.Manager || newLevel == BoardLevel.Manager || otherManagers > 0) return null;
        return "A board needs at least one manager.";
    }

    // Items assigned to someone who leaves the board go to a person who can still open it.
    public static string? HandoverError(int itemsToMove, int? targetId, int leavingId, bool targetHasAccess)
    {
        if (UserRules.ReassignError(itemsToMove, targetId, leavingId, targetId is not null) is { } error) return error;
        return itemsToMove > 0 && !targetHasAccess ? "Choose someone who is on this board to take over their items." : null;
    }
}
