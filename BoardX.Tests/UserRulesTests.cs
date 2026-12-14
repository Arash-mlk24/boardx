using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class UserRulesTests
{
    [Fact]
    public void LastAdmin_CannotLoseTheAdminRole() =>
        Assert.Equal("At least one admin is required.", UserRules.RoleChangeError(UserRole.Admin, UserRole.Member, false, otherAdmins: 0));

    [Fact]
    public void AdminWithAnotherAdmin_MayBeDemoted() =>
        Assert.Null(UserRules.RoleChangeError(UserRole.Admin, UserRole.Developer, false, otherAdmins: 1));

    [Fact]
    public void FirstAdmin_KeepsTheRoleEvenWithOtherAdmins() =>
        Assert.NotNull(UserRules.RoleChangeError(UserRole.Admin, UserRole.Member, true, otherAdmins: 3));

    [Theory]
    [InlineData(UserRole.Member, UserRole.Admin)]
    [InlineData(UserRole.Member, UserRole.Developer)]
    [InlineData(UserRole.Admin, UserRole.Admin)]
    public void OtherChanges_AreAllowed(UserRole from, UserRole to) =>
        Assert.Null(UserRules.RoleChangeError(from, to, false, otherAdmins: 0));

    [Fact]
    public void Delete_RefusesFirstAdminSelfAndLastAdmin()
    {
        Assert.NotNull(UserRules.DeleteError(UserRole.Admin, true, false, 2));
        Assert.Equal("You can't delete your own account.", UserRules.DeleteError(UserRole.Member, false, true, 2));
        Assert.Equal("At least one admin is required.", UserRules.DeleteError(UserRole.Admin, false, false, 0));
    }

    [Fact]
    public void Delete_AllowsOrdinaryUsersAndSpareAdmins()
    {
        Assert.Null(UserRules.DeleteError(UserRole.Member, false, false, 0));
        Assert.Null(UserRules.DeleteError(UserRole.Admin, false, false, 1));
    }

    [Fact]
    public void Reassign_NotNeededWithoutItems() =>
        Assert.Null(UserRules.ReassignError(itemsToMove: 0, targetId: null, deletedId: 5, targetExists: false));

    [Fact]
    public void Reassign_NeedsATargetWhenThereAreItems() =>
        Assert.Equal("Choose who takes over their items.", UserRules.ReassignError(3, null, 5, false));

    [Theory]
    [InlineData(5, true)]
    [InlineData(9, false)]
    public void Reassign_TargetMustBeAnotherExistingUser(int target, bool exists) =>
        Assert.Equal("Choose another user to take over their items.", UserRules.ReassignError(3, target, 5, exists));

    [Fact]
    public void Reassign_AcceptsAnotherUser() =>
        Assert.Null(UserRules.ReassignError(3, 7, 5, true));
}
