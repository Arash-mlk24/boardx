namespace BoardX.Helpers;

// An item and everything under it live on one board, so access to a board never has to look across boards.
public static class HierarchyRules
{
    public static string? ParentBoardError(int itemBoardId, int parentBoardId) =>
        itemBoardId == parentBoardId ? null : "A child stays on its parent's board. Change the board on the top item.";

    public static bool SameBoard(int itemBoardId, int blockerBoardId) => itemBoardId == blockerBoardId;
}
