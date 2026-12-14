using BoardX.Models;

namespace BoardX.Helpers;

public record SupportRow(int Id, string Key, string Title, KanbanTaskPriority Priority, KanbanTaskStatus Status, DateTime CreatedAt, DateTime? DoneAt);

// To = null means "and older".
public record AgeBucket(int From, int? To, int Count);

public record StatusCount(KanbanTaskStatus Status, int Count);

public record WeekFlow(DateTime Start, int Opened, int Done);

public record SupportSummary(
    int Open,
    int Waiting,
    int Active,
    int InReview,
    int OldestDays,
    int OpenedInRange,
    int DoneInRange,
    double? MedianDaysToDone,
    int? WithinAWeekPercent,
    IReadOnlyList<AgeBucket> Ages,
    IReadOnlyList<StatusCount> Statuses,
    IReadOnlyList<WeekFlow> Weeks,
    IReadOnlyList<SupportRow> Oldest);

public static class SupportMetrics
{
    public static readonly int[] RangeWeeks = [4, 8, 12];
    public const int OldestShown = 10;

    private static readonly (int From, int? To)[] AgeEdges = [(0, 2), (3, 7), (8, 14), (15, null)];

    // A report is open until it is Done; Review still waits for a person to confirm.
    public static bool IsOpen(KanbanTaskStatus status) => status != KanbanTaskStatus.Done;

    public static int ClampWeeks(int weeks) => RangeWeeks.Contains(weeks) ? weeks : RangeWeeks[1];

    public static double DaysToDone(SupportRow row) => Math.Max(0, ((row.DoneAt ?? row.CreatedAt) - row.CreatedAt).TotalDays);

    public static double? Median(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return null;
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    public static SupportSummary Build(IReadOnlyCollection<SupportRow> rows, DateTime nowUtc, int weeks)
    {
        weeks = ClampWeeks(weeks);
        var open = rows.Where(r => IsOpen(r.Status)).ToList();

        var ages = open.Select(r => TriageRules.AgeInDays(r.CreatedAt, nowUtc)).ToList();
        var buckets = AgeEdges.Select(e => new AgeBucket(e.From, e.To, ages.Count(a => a >= e.From && (e.To is null || a <= e.To)))).ToList();

        var statuses = BoardLists.For(WorkItemType.Support).Where(IsOpen)
            .Select(s => new StatusCount(s, open.Count(r => r.Status == s)))
            .ToList();

        var windowStart = nowUtc.AddDays(-7 * weeks);
        var flow = Enumerable.Range(0, weeks).Select(i =>
        {
            var start = windowStart.AddDays(7 * i);
            var end = start.AddDays(7);
            return new WeekFlow(start,
                rows.Count(r => r.CreatedAt >= start && r.CreatedAt < end),
                rows.Count(r => r.DoneAt is { } d && d >= start && d < end));
        }).ToList();

        var finished = rows.Where(r => r.DoneAt is { } d && d >= windowStart && d <= nowUtc).ToList();
        var times = finished.Select(DaysToDone).ToList();

        return new SupportSummary(
            open.Count,
            open.Count(r => BoardLists.StageOf(r.Status) == ListStage.NotStarted),
            open.Count(r => BoardLists.StageOf(r.Status) == ListStage.Active),
            open.Count(r => BoardLists.StageOf(r.Status) == ListStage.Review),
            ages.Count == 0 ? 0 : ages.Max(),
            flow.Sum(w => w.Opened),
            finished.Count,
            Median(times),
            times.Count == 0 ? null : times.Count(t => t <= 7) * 100 / times.Count,
            buckets,
            statuses,
            flow,
            open.OrderBy(r => r.CreatedAt).ThenByDescending(r => r.Priority).Take(OldestShown).ToList());
    }
}
