namespace BoardX.Services;

// The pictures people can choose from live in wwwroot/avatars as avatar-01 ... avatar-20.
// Any of png, webp, jpg or svg works; the first one found wins, so real images can replace the placeholders by dropping files in.
public class AvatarCatalog(IWebHostEnvironment env)
{
    public const int Count = 20;

    private static readonly string[] Extensions = [".png", ".webp", ".jpg", ".jpeg", ".svg"];

    public static IReadOnlyList<string> Ids { get; } = Enumerable.Range(1, Count).Select(i => i.ToString("00")).ToList();

    public string? UrlFor(string? id)
    {
        if (id is null || !Ids.Contains(id)) return null;
        foreach (var ext in Extensions)
        {
            if (File.Exists(Path.Combine(env.WebRootPath, "avatars", $"avatar-{id}{ext}"))) return $"avatars/avatar-{id}{ext}";
        }
        return null;
    }
}
