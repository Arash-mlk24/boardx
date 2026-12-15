using System.Security.Claims;
using BoardX.Models;

namespace BoardX.Helpers;

public enum ItemAction
{
    View,
    Create,
    Edit,
    Delete
}

public enum Permission
{
    ViewBusiness, CreateBusiness, EditBusiness, DeleteBusiness,
    ViewSupport, CreateSupport, EditSupport, DeleteSupport,
    ViewProduct, CreateProduct, EditProduct, DeleteProduct,
    ViewTechnical, CreateTechnical, EditTechnical, DeleteTechnical,
    ViewRequirements,
    ViewSprints,
    ManageSprints,
    ManageDocs,
    ManageBoards,
    CreateBoards,
    ManageUsers,
    ManageSettings,
    LogTime,
    ViewTimeReport,
    TriageSupport,
    ViewSupportDashboard,
    ViewReleaseNotes
}

// Fixed roles in code. Each role is built from another one with inclusions and exclusions, so the
// differences between roles read as a short list instead of a matrix.
public static class RoleAccess
{
    private static readonly Dictionary<UserRole, HashSet<Permission>> Table = Build();

    private static Dictionary<UserRole, HashSet<Permission>> Build()
    {
        HashSet<Permission> Derive(IEnumerable<Permission> from, IEnumerable<Permission>? include = null, IEnumerable<Permission>? exclude = null)
        {
            var set = new HashSet<Permission>(from);
            set.UnionWith(include ?? []);
            set.ExceptWith(exclude ?? []);
            return set;
        }

        IEnumerable<Permission> Items(WorkItemType type, params ItemAction[] actions) => actions.Select(a => For(a, type));

        var admin = Derive(Enum.GetValues<Permission>());

        // Same as before roles existed: everything except running the installation.
        var member = Derive(admin, exclude: [Permission.ManageUsers, Permission.ManageSettings, Permission.ManageBoards, Permission.CreateBoards, Permission.ManageDocs, Permission.ViewTimeReport]);

        var productManager = Derive(member, include: [Permission.ManageDocs, Permission.CreateBoards]);

        // Reads everything; builds technical tasks and works on product items, but doesn't plan or scope.
        var developer = Derive(member,
            exclude:
            [
                Permission.ManageSprints,
                Permission.TriageSupport,
                .. Items(WorkItemType.Business, ItemAction.Create, ItemAction.Edit, ItemAction.Delete),
                .. Items(WorkItemType.Support, ItemAction.Create, ItemAction.Edit, ItemAction.Delete),
                .. Items(WorkItemType.Product, ItemAction.Create, ItemAction.Delete)
            ]);

        // Sees and files support reports, and the dashboard of how they are doing; nothing else.
        var supportAgent = Derive([], include: [.. Items(WorkItemType.Support, ItemAction.View, ItemAction.Create, ItemAction.Edit), Permission.ViewSupportDashboard]);

        return new()
        {
            [UserRole.Admin] = admin,
            [UserRole.Member] = member,
            [UserRole.ProductManager] = productManager,
            [UserRole.Developer] = developer,
            [UserRole.SupportAgent] = supportAgent
        };
    }

    public static Permission For(ItemAction action, WorkItemType type) => (type, action) switch
    {
        (WorkItemType.Business, ItemAction.View) => Permission.ViewBusiness,
        (WorkItemType.Business, ItemAction.Create) => Permission.CreateBusiness,
        (WorkItemType.Business, ItemAction.Edit) => Permission.EditBusiness,
        (WorkItemType.Business, ItemAction.Delete) => Permission.DeleteBusiness,
        (WorkItemType.Support, ItemAction.View) => Permission.ViewSupport,
        (WorkItemType.Support, ItemAction.Create) => Permission.CreateSupport,
        (WorkItemType.Support, ItemAction.Edit) => Permission.EditSupport,
        (WorkItemType.Support, ItemAction.Delete) => Permission.DeleteSupport,
        (WorkItemType.Product, ItemAction.View) => Permission.ViewProduct,
        (WorkItemType.Product, ItemAction.Create) => Permission.CreateProduct,
        (WorkItemType.Product, ItemAction.Edit) => Permission.EditProduct,
        (WorkItemType.Product, ItemAction.Delete) => Permission.DeleteProduct,
        (WorkItemType.Technical, ItemAction.View) => Permission.ViewTechnical,
        (WorkItemType.Technical, ItemAction.Create) => Permission.CreateTechnical,
        (WorkItemType.Technical, ItemAction.Edit) => Permission.EditTechnical,
        _ => Permission.DeleteTechnical
    };

    public static bool Can(UserRole role, Permission permission) => Table[role].Contains(permission);

    public static bool Can(UserRole role, ItemAction action, WorkItemType type) => Can(role, For(action, type));

    public static IReadOnlyList<WorkItemType> TypesFor(UserRole role, ItemAction action) =>
        Enum.GetValues<WorkItemType>().Where(t => Can(role, action, t)).ToList();

    // Support agents have no sprints, requirements tree or board settings; they only see the board's support reports.
    public static bool CanUseBoard(UserRole role) => TypesFor(role, ItemAction.View).Count > 0;

    public static UserRole RoleOf(ClaimsPrincipal? user) =>
        Enum.TryParse<UserRole>(user?.FindFirst(ClaimTypes.Role)?.Value, out var role) ? role : UserRole.Member;

    // Display text and translation key.
    public static string Label(UserRole role) => role switch
    {
        UserRole.SupportAgent => "Support agent",
        UserRole.ProductManager => "Product manager",
        _ => role.ToString()
    };

    // What the Users page tells an admin about each role.
    public static string Describe(UserRole role) => role switch
    {
        UserRole.Admin => "Everything, including users, boards and settings.",
        UserRole.Member => "Works on every item type and plans sprints. Can't manage users, boards, docs or settings.",
        UserRole.ProductManager => "Like a member, and also manages the document library and creates boards.",
        UserRole.Developer => "Sees everything; creates technical tasks and works on product items. Can't plan sprints or edit business and support items.",
        _ => "Sees and files support reports only."
    };
}
