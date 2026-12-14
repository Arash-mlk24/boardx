using System.Text;
using System.Text.RegularExpressions;
using BoardX.Models;

namespace BoardX.Helpers;

public record ReleaseEntry(int Id, string Key, string Title, WorkItemType Type, bool IsBug, DateTime DoneAt);

// Title is an English translation key.
public record ReleaseSection(string Title, IReadOnlyList<ReleaseEntry> Entries);

public static partial class ReleaseNotes
{
    public const string NewAndImproved = "New and improved";
    public const string Fixes = "Fixes";
    public const string UnderTheHood = "Under the hood";

    // Notes are about what users get: product items. Technical tasks are the engineering detail behind them.
    public static bool CanAppear(WorkItemType type) => type is WorkItemType.Product or WorkItemType.Technical;

    public static IReadOnlyList<ReleaseSection> Sections(IEnumerable<ReleaseEntry> entries, bool includeTechnical)
    {
        var list = entries.Where(e => e.Type == WorkItemType.Product || (includeTechnical && e.Type == WorkItemType.Technical))
            .OrderBy(e => e.DoneAt).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();

        return new[]
        {
            new ReleaseSection(NewAndImproved, list.Where(e => e.Type == WorkItemType.Product && !e.IsBug).ToList()),
            new ReleaseSection(Fixes, list.Where(e => e.Type == WorkItemType.Product && e.IsBug).ToList()),
            new ReleaseSection(UnderTheHood, list.Where(e => e.Type == WorkItemType.Technical).ToList())
        }.Where(s => s.Entries.Count > 0).ToList();
    }

    public static string ToMarkdown(string heading, IEnumerable<ReleaseSection> sections, bool showKeys, Func<string, string> translate)
    {
        var sb = new StringBuilder();
        sb.Append("# ").Append(Escape(heading)).Append("\n");
        foreach (var section in sections)
        {
            sb.Append("\n## ").Append(Escape(translate(section.Title))).Append("\n\n");
            foreach (var e in section.Entries)
            {
                sb.Append("- ").Append(Escape(e.Title));
                if (showKeys) sb.Append(" (").Append(e.Key).Append(')');
                sb.Append('\n');
            }
        }
        return sb.ToString();
    }

    // Titles are plain text: keep markdown characters in them from changing the layout.
    public static string Escape(string text)
    {
        var single = Whitespace().Replace(text, " ").Trim();
        var escaped = Special().Replace(single, "\\$0");
        return escaped.StartsWith("- ") || escaped.StartsWith("+ ") ? "\\" + escaped : escaped;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[\\`*_{}\[\]<>#|~]")]
    private static partial Regex Special();
}
