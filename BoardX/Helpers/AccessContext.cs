using BoardX.Models;

namespace BoardX.Helpers;

// Everything that decides what one person may do with items: their role and their level on each board. Built once per
// request from the database (AccessLoader), then handed to every check, so a board check can't be forgotten.
// Admins are managers of every board without being members.
public sealed class AccessContext(int userId, UserRole role, IReadOnlyDictionary<int, BoardLevel> levels)
{
    public int UserId { get; } = userId;
    public UserRole Role { get; } = role;
    public bool IsAdmin => Role == UserRole.Admin;

    // The boards this person is a member of. Meaningless for admins, who see every board.
    public IReadOnlyCollection<int> MemberBoardIds => levels.Keys.ToList();

    public BoardLevel? LevelOn(int boardId) =>
        IsAdmin ? BoardLevel.Manager : levels.TryGetValue(boardId, out var level) ? level : null;

    public bool Can(BoardPermission permission, int boardId) => BoardAccess.Can(Role, LevelOn(boardId), permission);

    public bool CanSee(int boardId) => Can(BoardPermission.View, boardId);

    // Creating boards is a role permission (admins and product managers); changing one also needs to be its Manager.
    public bool CanCreateBoards => RoleAccess.Can(Role, Permission.CreateBoards);

    public bool CanManageBoard(int boardId) => CanCreateBoards && Can(BoardPermission.ManageBoard, boardId);
}
