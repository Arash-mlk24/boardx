using System.Security.Claims;
using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class RoleAccessTests
{
    private static readonly WorkItemType[] AllTypes = Enum.GetValues<WorkItemType>();

    [Fact]
    public void Admin_HasEveryPermission() =>
        Assert.All(Enum.GetValues<Permission>(), p => Assert.True(RoleAccess.Can(UserRole.Admin, p)));

    [Fact]
    public void Member_KeepsTheOldBehaviour()
    {
        Assert.All(AllTypes, t => Assert.True(RoleAccess.Can(UserRole.Member, ItemAction.Delete, t)));
        Assert.True(RoleAccess.Can(UserRole.Member, Permission.ManageSprints));
        Assert.False(RoleAccess.Can(UserRole.Member, Permission.ManageUsers));
        Assert.False(RoleAccess.Can(UserRole.Member, Permission.ManageBoards));
        Assert.False(RoleAccess.Can(UserRole.Member, Permission.ManageSettings));
        Assert.False(RoleAccess.Can(UserRole.Member, Permission.ManageDocs));
    }

    [Fact]
    public void ProductManager_AddsDocsToMember()
    {
        Assert.True(RoleAccess.Can(UserRole.ProductManager, Permission.ManageDocs));
        Assert.False(RoleAccess.Can(UserRole.ProductManager, Permission.ManageUsers));
        Assert.Equal(AllTypes, RoleAccess.TypesFor(UserRole.ProductManager, ItemAction.Create));
    }

    [Fact]
    public void OnlyAdminsAndProductManagers_CreateBoards()
    {
        Assert.True(RoleAccess.Can(UserRole.Admin, Permission.CreateBoards));
        Assert.True(RoleAccess.Can(UserRole.ProductManager, Permission.CreateBoards));
        Assert.All([UserRole.Member, UserRole.Developer, UserRole.SupportAgent], r => Assert.False(RoleAccess.Can(r, Permission.CreateBoards)));
        Assert.False(RoleAccess.Can(UserRole.ProductManager, Permission.ManageBoards));
    }

    [Fact]
    public void Developer_SeesAllButOnlyBuildsTechnicalWork()
    {
        Assert.Equal(AllTypes, RoleAccess.TypesFor(UserRole.Developer, ItemAction.View));
        Assert.Equal([WorkItemType.Technical], RoleAccess.TypesFor(UserRole.Developer, ItemAction.Create));
        Assert.True(RoleAccess.Can(UserRole.Developer, ItemAction.Edit, WorkItemType.Product));
        Assert.False(RoleAccess.Can(UserRole.Developer, ItemAction.Edit, WorkItemType.Business));
        Assert.False(RoleAccess.Can(UserRole.Developer, ItemAction.Edit, WorkItemType.Support));
        Assert.False(RoleAccess.Can(UserRole.Developer, ItemAction.Delete, WorkItemType.Product));
        Assert.False(RoleAccess.Can(UserRole.Developer, Permission.ManageSprints));
        Assert.True(RoleAccess.Can(UserRole.Developer, Permission.ViewSprints));
    }

    [Fact]
    public void SupportAgent_OnlySeesAndFilesSupportReports()
    {
        Assert.Equal([WorkItemType.Support], RoleAccess.TypesFor(UserRole.SupportAgent, ItemAction.View));
        Assert.Equal([WorkItemType.Support], RoleAccess.TypesFor(UserRole.SupportAgent, ItemAction.Create));
        Assert.Equal([WorkItemType.Support], RoleAccess.TypesFor(UserRole.SupportAgent, ItemAction.Edit));
        Assert.Empty(RoleAccess.TypesFor(UserRole.SupportAgent, ItemAction.Delete));
        Assert.False(RoleAccess.Can(UserRole.SupportAgent, Permission.ViewSprints));
        Assert.False(RoleAccess.Can(UserRole.SupportAgent, Permission.ViewRequirements));
        Assert.False(RoleAccess.Can(UserRole.SupportAgent, Permission.ManageDocs));
    }

    [Fact]
    public void EveryRole_CanCreateOnlyWhatItCanView()
    {
        foreach (var role in Enum.GetValues<UserRole>())
        foreach (var type in AllTypes)
        foreach (var action in new[] { ItemAction.Create, ItemAction.Edit, ItemAction.Delete })
        {
            if (RoleAccess.Can(role, action, type)) Assert.True(RoleAccess.Can(role, ItemAction.View, type), $"{role} {action} {type}");
        }
    }

    [Fact]
    public void EveryItemActionAndTypeMapsToItsOwnPermission()
    {
        var all = from t in AllTypes from a in Enum.GetValues<ItemAction>() select RoleAccess.For(a, t);
        Assert.Equal(AllTypes.Length * Enum.GetValues<ItemAction>().Length, all.Distinct().Count());
    }

    [Fact]
    public void ExistingRolesKeepTheirStoredNumbers()
    {
        Assert.Equal(0, (int)UserRole.Member);
        Assert.Equal(1, (int)UserRole.Admin);
    }

    [Fact]
    public void RoleOf_ReadsTheClaimAndDefaultsToMember()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SupportAgent")], "test"));
        Assert.Equal(UserRole.SupportAgent, RoleAccess.RoleOf(principal));
        Assert.Equal(UserRole.Member, RoleAccess.RoleOf(new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.Equal(UserRole.Member, RoleAccess.RoleOf(null));
    }

    [Fact]
    public void TaskChecks_NeedBothTheSharingRuleAndTheRole()
    {
        static AccessContext On(int userId, UserRole role) =>
            new(userId, role, new Dictionary<int, BoardLevel> { [0] = BoardLevel.Contributor });

        var report = new KanbanTask { Type = WorkItemType.Support, IsPrivate = true, OwnerId = 1 };
        Assert.False(report.CanView(On(2, UserRole.SupportAgent)));
        Assert.True(report.CanView(On(1, UserRole.SupportAgent)));

        var product = new KanbanTask { Type = WorkItemType.Product };
        Assert.False(product.CanView(On(1, UserRole.SupportAgent)));
        Assert.True(product.CanEdit(On(1, UserRole.Developer)));
        Assert.False(product.CanDelete(On(1, UserRole.Developer)));
        Assert.True(product.CanDelete(On(1, UserRole.Member)));
    }

    [Fact]
    public void Describe_CoversEveryRole() =>
        Assert.All(Enum.GetValues<UserRole>(), r => Assert.False(string.IsNullOrWhiteSpace(RoleAccess.Describe(r))));

    [Theory]
    [InlineData(UserRole.Admin, true)]
    [InlineData(UserRole.Member, true)]
    [InlineData(UserRole.ProductManager, true)]
    [InlineData(UserRole.SupportAgent, true)]
    [InlineData(UserRole.Developer, false)]
    public void SupportPage_IsForWhoeverCanFileReports(UserRole role, bool allowed) =>
        Assert.Equal(allowed, RoleAccess.Can(role, Permission.CreateSupport));

    [Fact]
    public void TimeLogging_IsForEveryoneButSupportAgents_AndTheReportForAdminsOnly()
    {
        Assert.All([UserRole.Admin, UserRole.Member, UserRole.ProductManager, UserRole.Developer], r => Assert.True(RoleAccess.Can(r, Permission.LogTime)));
        Assert.False(RoleAccess.Can(UserRole.SupportAgent, Permission.LogTime));
        Assert.True(RoleAccess.Can(UserRole.Admin, Permission.ViewTimeReport));
        Assert.All([UserRole.Member, UserRole.ProductManager, UserRole.Developer, UserRole.SupportAgent], r => Assert.False(RoleAccess.Can(r, Permission.ViewTimeReport)));
    }

    [Fact]
    public void Triage_IsForTheRolesThatScopeWork()
    {
        Assert.All([UserRole.Admin, UserRole.Member, UserRole.ProductManager], r => Assert.True(RoleAccess.Can(r, Permission.TriageSupport)));
        Assert.All([UserRole.Developer, UserRole.SupportAgent], r => Assert.False(RoleAccess.Can(r, Permission.TriageSupport)));
    }

    [Fact]
    public void SupportDashboard_IsForEveryoneWhoSeesSupportReports()
    {
        Assert.All(Enum.GetValues<UserRole>(), r => Assert.True(RoleAccess.Can(r, Permission.ViewSupportDashboard)));
    }

    [Fact]
    public void ReleaseNotes_AreForRolesThatSeeProductWork()
    {
        Assert.All([UserRole.Admin, UserRole.Member, UserRole.ProductManager, UserRole.Developer], r => Assert.True(RoleAccess.Can(r, Permission.ViewReleaseNotes)));
        Assert.False(RoleAccess.Can(UserRole.SupportAgent, Permission.ViewReleaseNotes));
    }
}
