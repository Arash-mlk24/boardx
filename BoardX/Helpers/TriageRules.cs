using BoardX.Models;

namespace BoardX.Helpers;

public static class TriageRules
{
    // A report waits for triage while nobody has started on it and no product item has been made from it.
    public static bool NeedsTriage(WorkItemType type, KanbanTaskStatus status, int childCount) =>
        type == WorkItemType.Support && childCount == 0 && BoardLists.StageOf(status) == ListStage.NotStarted;

    // The product template with the report's text under Problem. The report's own headings drop a level so the
    // template's sections stay the top-level ones.
    public static string ProductDescription(string reportKey, string reportDescription)
    {
        var quoted = string.Join('\n', reportDescription.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.StartsWith('#') ? "#" + l : l));
        var problem = $"Reported in {reportKey}.\n\n{quoted.Trim()}\n";
        return WorkItemTemplates.For(WorkItemType.Product).Replace("## Problem\n\n\n", $"## Problem\n\n{problem}\n", StringComparison.Ordinal);
    }

    // The report's own words without the template headings, cut for a list row; empty when nothing was written.
    public static string Summary(string description, int maxLength = 240)
    {
        var text = string.Join(' ', description.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#')));
        return text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";
    }

    public static int AgeInDays(DateTime createdUtc, DateTime nowUtc) => Math.Max(0, (int)(nowUtc.Date - createdUtc.Date).TotalDays);

    // High priority first, then the one that has waited longest.
    public static IOrderedEnumerable<T> Order<T>(IEnumerable<T> items, Func<T, KanbanTaskPriority> priority, Func<T, DateTime> created) =>
        items.OrderByDescending(priority).ThenBy(created);
}
