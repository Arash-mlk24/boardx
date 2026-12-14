using BoardX.Models;

namespace BoardX.Helpers;

// Who may lose the Admin role or the account. Errors are English translation keys.
public static class UserRules
{
    public static string? RoleChangeError(UserRole from, UserRole to, bool isBootstrapAdmin, int otherAdmins)
    {
        if (from != UserRole.Admin || to == UserRole.Admin) return null;
        if (isBootstrapAdmin) return "The first admin always keeps the Admin role.";
        return otherAdmins == 0 ? "At least one admin is required." : null;
    }

    public static string? DeleteError(UserRole role, bool isBootstrapAdmin, bool isSelf, int otherAdmins)
    {
        if (isBootstrapAdmin) return "The first admin can't be deleted.";
        if (isSelf) return "You can't delete your own account.";
        return role == UserRole.Admin && otherAdmins == 0 ? "At least one admin is required." : null;
    }

    // Items assigned to a deleted user go to someone else, so one has to be named whenever there are items to hand over.
    public static string? ReassignError(int itemsToMove, int? targetId, int deletedId, bool targetExists)
    {
        if (itemsToMove == 0) return null;
        if (targetId is null) return "Choose who takes over their items.";
        return targetId == deletedId || !targetExists ? "Choose another user to take over their items." : null;
    }
}
