using System.Text.RegularExpressions;

namespace BoardX.Helpers;

public static partial class Mentions
{
    // @username at the start of the text or after whitespace/punctuation, so e-mail addresses don't count.
    [GeneratedRegex(@"(?<![\w@.])@([A-Za-z0-9_][A-Za-z0-9_.-]*[A-Za-z0-9_]|[A-Za-z0-9_])")]
    private static partial Regex MentionPattern();

    public static IReadOnlyList<string> Extract(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : MentionPattern().Matches(text)
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    public static bool IsMentioned(string? text, string username) =>
        Extract(text).Contains(username, StringComparer.OrdinalIgnoreCase);

    // Marks known users as bold before markdown rendering; unknown @words stay plain text.
    public static string Highlight(string? text, IReadOnlyCollection<string> knownUsernames) =>
        string.IsNullOrEmpty(text)
            ? string.Empty
            : MentionPattern().Replace(text, m =>
                knownUsernames.Contains(m.Groups[1].Value, StringComparer.OrdinalIgnoreCase) ? $"**{m.Value}**" : m.Value);
}
