using BoardX.Helpers;
using BoardX.Models;

namespace BoardX.Tests;

public class DueRemindersTests
{
    private static readonly DateTime Today = new(2026, 12, 13);
    private static readonly User Ana = new() { Id = 1, Name = "Ana" };
    private static readonly User Bo = new() { Id = 2, Name = "Bo" };

    private static KanbanTask Item(User u, int? dueInDays, KanbanTaskStatus status = KanbanTaskStatus.ToDo, bool isPrivate = false) => new()
    {
        UserId = u.Id, User = u, Status = status, IsPrivate = isPrivate,
        EstimatedDeliveryDate = dueInDays is { } d ? Today.AddDays(d) : null
    };

    [Fact]
    public void Select_TakesOpenItemsDueByTomorrowPerAssignee()
    {
        var items = new[]
        {
            Item(Ana, 1), Item(Ana, -3), Item(Ana, 2), Item(Ana, 0, KanbanTaskStatus.Done),
            Item(Bo, 0), Item(Bo, 0, isPrivate: true), Item(Bo, null)
        };
        var reminders = DueReminders.Select(items, Today);

        Assert.Equal(["Ana", "Bo"], reminders.Select(r => r.Assignee.Name));
        Assert.Equal(2, reminders[0].Items.Count);
        Assert.Equal(Today.AddDays(-3), reminders[0].Items[0].EstimatedDeliveryDate);
        Assert.Single(reminders[1].Items);
    }

    [Theory]
    [InlineData(7, null, false)]
    [InlineData(8, null, true)]
    [InlineData(9, "2026-12-13", false)]
    [InlineData(9, "2026-12-12", true)]
    public void IsDue_OncePerDayAfterEight(int hour, string? last, bool expected) =>
        Assert.Equal(expected, DueReminders.IsDue(Today.AddHours(hour), last is null ? null : DateTime.Parse(last)));
}
