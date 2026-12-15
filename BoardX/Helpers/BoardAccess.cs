using BoardX.Models;

namespace BoardX.Helpers;

public enum BoardPermission
{
    View,
    Comment,
    Create,
    Edit,
    Delete,
    PlanSprints,
    LogTime,
    ManageBoard
}

// What a board membership allows. It is a second gate next to RoleAccess: an action needs the role to allow the
// item type and the person's level on that board to allow the action. Admins are managers of every board.
public static class BoardAccess
{
    public static bool Can(BoardLevel level, BoardPermission permission) => permission switch
    {
        BoardPermission.View or BoardPermission.Comment => true,
        BoardPermission.ManageBoard => level == BoardLevel.Manager,
        _ => level >= BoardLevel.Contributor
    };

    public static bool Can(UserRole role, BoardLevel? level, BoardPermission permission) =>
        role == UserRole.Admin || (level is { } l && Can(l, permission));

    public static string Label(BoardLevel level) => level switch
    {
        BoardLevel.Viewer => "Viewer",
        BoardLevel.Contributor => "Contributor",
        _ => "Manager"
    };

    public static string Description(BoardLevel level) => level switch
    {
        BoardLevel.Viewer => "Can see items and comment.",
        BoardLevel.Contributor => "Can work on items: create, edit, move, plan sprints and log time.",
        _ => "Can also change the board's settings and who has access."
    };
}
