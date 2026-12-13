namespace BoardX.Models;

// Labels are shared by all boards, like the rest of BoardX's structure.
public class Label
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = LabelColors.All[0];

    public ICollection<KanbanTask> Tasks { get; set; } = [];
}

public static class LabelColors
{
    // Tailwind colour names; the CDN build needs the full class strings, see LabelColors.Classes.
    public static readonly string[] All = ["sky", "emerald", "amber", "rose", "violet", "slate"];

    public static string Classes(string color) => color switch
    {
        "emerald" => "bg-emerald-500/15 text-emerald-400",
        "amber" => "bg-amber-500/15 text-amber-400",
        "rose" => "bg-rose-500/15 text-rose-400",
        "violet" => "bg-violet-500/15 text-violet-400",
        "slate" => "bg-slate-500/20 text-slate-300",
        _ => "bg-sky-500/15 text-sky-400"
    };
}
