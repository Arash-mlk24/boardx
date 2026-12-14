using BoardX.Helpers;

namespace BoardX.Tests;

public class BoardFilterTests
{
    [Fact]
    public void Default_IsEmpty_AndAnyChoiceIsNot()
    {
        Assert.True(new BoardFilter().IsEmpty);
        Assert.False(new BoardFilter(OnlyMine: true).IsEmpty);
        Assert.False(new BoardFilter(GroupBy: 2).IsEmpty);
        Assert.False(new BoardFilter(Search: "login").IsEmpty);
    }

    [Fact]
    public void Json_RoundTrips()
    {
        var filter = new BoardFilter(OnlyMine: true, OnlyBlocked: true, UserId: 4, Type: 3, Priority: 2, Discipline: 1, Label: 9, Search: "export", GroupBy: 1);
        Assert.Equal(filter, BoardFilter.FromJson(filter.ToJson()));
    }

    [Fact]
    public void Json_TrimsSearch() =>
        Assert.Equal("login", BoardFilter.FromJson(new BoardFilter(Search: "  login ").ToJson()).Search);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    public void FromJson_FallsBackToEmpty(string? json) => Assert.True(BoardFilter.FromJson(json).IsEmpty);

    [Fact]
    public void FromJson_IgnoresUnknownFieldsFromNewerVersions() =>
        Assert.Equal(new BoardFilter(OnlyBugs: true), BoardFilter.FromJson("{\"OnlyBugs\":true,\"Sprint\":\"active\"}"));

    [Fact]
    public void Sanitized_DropsPartsThatNoLongerExist()
    {
        var saved = new BoardFilter(OnlyMine: true, UserId: 7, Label: 5, Type: 9, Priority: 4, Discipline: 8, GroupBy: 9, Search: " a ");
        var clean = saved.Sanitized(userIds: [1, 2], labelIds: [3], typeCount: 4, priorityCount: 3, disciplineCount: 3, groupCount: 4);
        Assert.Equal(new BoardFilter(OnlyMine: true, Search: "a"), clean);
    }

    [Fact]
    public void Sanitized_KeepsValidParts()
    {
        var saved = new BoardFilter(UserId: 2, Label: 3, Type: 4, Priority: 3, Discipline: 3, GroupBy: 3);
        Assert.Equal(saved, saved.Sanitized([1, 2], [3], 4, 3, 3, 4));
    }

    [Theory]
    [InlineData("  My   bugs  ", "My bugs")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void CleanName_CollapsesWhitespace(string? input, string expected) => Assert.Equal(expected, BoardFilter.CleanName(input));

    [Fact]
    public void CleanName_CutsLongNames() =>
        Assert.True(BoardFilter.CleanName(new string('a', 100)).Length <= BoardFilter.MaxNameLength);
}
