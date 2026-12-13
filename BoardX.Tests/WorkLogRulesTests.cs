using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class WorkLogRulesTests
{
    private static readonly DateTime Day = new(2026, 12, 13);

    private static WorkLog Log(int user, string name, int fromHour, int toHour) => new()
    {
        UserId = user, User = new User { Name = name },
        StartedAt = Day.AddHours(fromHour), EndedAt = Day.AddHours(toHour)
    };

    [Fact]
    public void Validate_AcceptsAPeriodWithinOneDay() =>
        Assert.Null(WorkLogRules.Validate(Day.AddHours(9), Day.AddHours(10.5), ""));

    [Fact]
    public void Validate_RejectsEndNotAfterStart()
    {
        Assert.NotNull(WorkLogRules.Validate(Day.AddHours(10), Day.AddHours(10), ""));
        Assert.NotNull(WorkLogRules.Validate(Day.AddHours(10), Day.AddHours(9), ""));
    }

    [Fact]
    public void Validate_RejectsAPeriodAcrossMidnight() =>
        Assert.NotNull(WorkLogRules.Validate(Day.AddHours(23), Day.AddDays(1).AddHours(1), ""));

    [Fact]
    public void Validate_RejectsALongNote() =>
        Assert.NotNull(WorkLogRules.Validate(Day.AddHours(9), Day.AddHours(10), new string('x', WorkLogRules.MaxNoteLength + 1)));

    [Fact]
    public void Minutes_AndTotal() =>
        Assert.Equal(180, WorkLogRules.TotalMinutes([Log(1, "A", 9, 11), Log(1, "A", 13, 14)]));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(59, 0, 59)]
    [InlineData(90, 1, 30)]
    [InlineData(600, 10, 0)]
    public void Split_GivesHoursAndMinutes(int total, int hours, int minutes) =>
        Assert.Equal((hours, minutes), WorkLogRules.Split(total));

    [Theory]
    [InlineData(90, "{0}h {1}m")]
    [InlineData(120, "{0}h")]
    [InlineData(45, "{0}m")]
    public void Text_PicksTheShortestPattern(int total, string key) =>
        Assert.Equal(key, WorkLogRules.Text(total, (k, _) => k));

    [Fact]
    public void Combine_JoinsTheDayAndTime()
    {
        Assert.Equal(Day.AddHours(9).AddMinutes(30), WorkLogRules.Combine(Day.AddHours(5), new TimeOnly(9, 30)));
        Assert.Null(WorkLogRules.Combine(Day, null));
    }

    [Fact]
    public void ByPerson_TotalsAndOrdersByTime()
    {
        var people = WorkLogRules.ByPerson([Log(1, "Ann", 9, 10), Log(2, "Bob", 9, 12), Log(1, "Ann", 13, 14)]);
        Assert.Equal(["Bob", "Ann"], people.Select(p => p.Name));
        Assert.Equal(180, people[0].Minutes);
        Assert.Equal(2, people[1].Entries);
        Assert.Equal(120, people[1].Minutes);
    }
}
