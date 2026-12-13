using BoardX.Models;

namespace BoardX.Helpers;

public record DueReminder(User Assignee, List<KanbanTask> Items);

public static class DueReminders
{
    public const int SendHour = 8;

    // Open, non-private items due by tomorrow, grouped per assignee; private items never notify anyone.
    public static List<DueReminder> Select(IEnumerable<KanbanTask> items, DateTime today) =>
        items.Where(t => !t.IsPrivate && t.Status != KanbanTaskStatus.Done
                         && t.EstimatedDeliveryDate is { } due && due.Date <= today.Date.AddDays(1))
            .GroupBy(t => t.UserId)
            .Select(g => new DueReminder(g.First().User, g.OrderBy(t => t.EstimatedDeliveryDate).ToList()))
            .OrderBy(r => r.Assignee.Name)
            .ToList();

    public static bool IsDue(DateTime now, DateTime? lastSentOn) =>
        now.Hour >= SendHour && (lastSentOn is null || lastSentOn.Value.Date < now.Date);

    public static string Line(KanbanTask t, DateTime today) =>
        $"{t.Key} {t.Title} ({(t.EstimatedDeliveryDate!.Value.Date < today.Date ? "overdue since" : "due")} {t.EstimatedDeliveryDate:yyyy-MM-dd})";
}
