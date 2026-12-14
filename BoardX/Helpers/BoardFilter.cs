using System.Text.Json;

namespace BoardX.Helpers;

// Everything the board's filter panel and quick chips can set, plus grouping. Zero means "any" for the id/enum fields;
// type, priority and discipline hold the enum value plus one, as the board's selects do.
public record BoardFilter(
    bool OnlyMine = false, bool OnlyBugs = false, bool OnlyOverdue = false, bool OnlyBlocked = false,
    int UserId = 0, int Type = 0, int Priority = 0, int Discipline = 0, int Label = 0,
    string Search = "", int GroupBy = 0)
{
    public const int MaxNameLength = 40;
    public const int MaxPerUser = 20;

    // True when the board would show everything in its normal layout.
    public bool IsEmpty => this == new BoardFilter();

    public string ToJson() => JsonSerializer.Serialize(this with { Search = Search.Trim() });

    public static BoardFilter FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new BoardFilter();
        try
        {
            var filter = JsonSerializer.Deserialize<BoardFilter>(json) ?? new BoardFilter();
            return filter with { Search = filter.Search?.Trim() ?? "" };
        }
        catch (JsonException)
        {
            return new BoardFilter();
        }
    }

    // A saved view can outlive the user, label or type it points at; those parts fall back to "any" instead of hiding every card.
    public BoardFilter Sanitized(IEnumerable<int> userIds, IEnumerable<int> labelIds, int typeCount, int priorityCount, int disciplineCount, int groupCount) => this with
    {
        UserId = UserId == 0 || userIds.Contains(UserId) ? UserId : 0,
        Label = Label == 0 || labelIds.Contains(Label) ? Label : 0,
        Type = Type >= 0 && Type <= typeCount ? Type : 0,
        Priority = Priority >= 0 && Priority <= priorityCount ? Priority : 0,
        Discipline = Discipline >= 0 && Discipline <= disciplineCount ? Discipline : 0,
        GroupBy = GroupBy >= 0 && GroupBy < groupCount ? GroupBy : 0,
        Search = (Search ?? "").Trim()
    };

    public static string CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxNameLength ? clean[..MaxNameLength].TrimEnd() : clean;
    }
}
