using BoardX.Models;

namespace BoardX.Helpers;

public static class SprintRules
{
    public static readonly int[] Points = [1, 2, 3, 5, 8];
    public const int DefaultLengthDays = 14;

    // Business requirements span many sprints, and a parent's progress comes from roll-up,
    // so only leaf work goes into a sprint.
    public static bool CanBeInSprint(WorkItemType type, bool hasChildren) =>
        type == WorkItemType.Technical || (type == WorkItemType.Product && !hasChildren);

    public static bool IsValidEstimate(int? estimate) => estimate is null || Points.Contains(estimate.Value);

    public static int SumPoints(IEnumerable<KanbanTask> tasks) => tasks.Sum(t => t.Estimate ?? 0);

    public static int FinishedPoints(IEnumerable<KanbanTask> tasks) =>
        tasks.Where(t => t.Status == KanbanTaskStatus.Done).Sum(t => t.Estimate ?? 0);

    public static string DefaultName(int existingCount) => $"Sprint {existingCount + 1}";

    // A new sprint starts the day after the latest one ends (or today), and lasts two weeks.
    public static (DateTime Start, DateTime End) DefaultDates(DateTime today, DateTime? latestEnd)
    {
        var start = latestEnd is { } end && end.Date >= today.Date ? end.Date.AddDays(1) : today.Date;
        return (start, start.AddDays(DefaultLengthDays - 1));
    }

    public static string? ValidateDates(DateTime start, DateTime end) =>
        end.Date < start.Date ? "The end date must be on or after the start date." : null;

    public static int DaysLeft(DateTime today, DateTime end) => Math.Max(0, (end.Date - today.Date).Days + 1);

    public static Dictionary<KanbanTaskStatus, int> ParseWipLimits(string? text)
    {
        var limits = new Dictionary<KanbanTaskStatus, int>();
        if (string.IsNullOrWhiteSpace(text)) return limits;

        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length == 2 && Enum.TryParse<KanbanTaskStatus>(pair[0], out var status)
                                 && int.TryParse(pair[1], out var limit) && limit > 0)
            {
                limits[status] = limit;
            }
        }
        return limits;
    }

    public static string FormatWipLimits(IReadOnlyDictionary<KanbanTaskStatus, int> limits) =>
        string.Join(';', limits.Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}"));
}
