using BoardX.Models;

namespace BoardX.Helpers;

public static class WorkLogRules
{
    public const int MaxNoteLength = 500;

    // Returns an English translation key, or null when the period is fine.
    public static string? Validate(DateTime start, DateTime end, string note)
    {
        if (end <= start) return "The end time must be after the start time.";
        if (start.Date != end.Date) return "A time entry has to stay within one day.";
        if (note.Length > MaxNoteLength) return "The note is too long.";
        return null;
    }

    public static int Minutes(WorkLog log) => (int)Math.Round((log.EndedAt - log.StartedAt).TotalMinutes);

    public static int TotalMinutes(IEnumerable<WorkLog> logs) => logs.Sum(Minutes);

    // "1h 30m" in the UI language; `format` is the localizer and the keys are the English patterns.
    public static string Text(int totalMinutes, Func<string, object[], string> format)
    {
        var (h, m) = Split(totalMinutes);
        return h > 0 && m > 0 ? format("{0}h {1}m", [DateHelper.Digits(h), DateHelper.Digits(m)])
            : h > 0 ? format("{0}h", [DateHelper.Digits(h)])
            : format("{0}m", [DateHelper.Digits(m)]);
    }

    public static (int Hours, int Minutes) Split(int totalMinutes) => (totalMinutes / 60, totalMinutes % 60);

    // Combines the picked day with a time-of-day; null when no time was entered.
    public static DateTime? Combine(DateTime day, TimeOnly? time) => time is { } t ? day.Date + t.ToTimeSpan() : null;

    public static IReadOnlyList<PersonTime> ByPerson(IEnumerable<WorkLog> logs) =>
        logs.GroupBy(l => l.UserId)
            .Select(g => new PersonTime(g.Key, g.First().User?.Name ?? "", g.Count(), TotalMinutes(g)))
            .OrderByDescending(p => p.Minutes)
            .ThenBy(p => p.Name)
            .ToList();
}

public record PersonTime(int UserId, string Name, int Entries, int Minutes);
