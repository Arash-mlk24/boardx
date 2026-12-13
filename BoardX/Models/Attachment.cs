namespace BoardX.Models;

// A file attached to an item (CommentId null) or to one of its comments. Bytes live in AttachmentBlob so lists never load them.
public class Attachment
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public KanbanTask? Task { get; set; }
    public int? CommentId { get; set; }
    public TaskComment? Comment { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AttachmentBlob? Blob { get; set; }

    public bool IsImage => AttachmentTypes.IsImage(ContentType);
}

public class AttachmentBlob
{
    public int AttachmentId { get; set; }
    public Attachment Attachment { get; set; } = null!;
    public byte[] Data { get; set; } = [];
}

public record PendingFile(string Name, byte[] Data);

public static class AttachmentTypes
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public const int MaxPerItem = 30;
    public const int MaxPerPick = 5;

    // The browser's file picker filter; the server checks the same list again.
    public const string Accept = ".png,.jpg,.jpeg,.gif,.webp,.pdf,.txt,.log,.md,.csv,.json,.zip";

    private static readonly Dictionary<string, string> ByExtension = new()
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".log"] = "text/plain",
        [".md"] = "text/markdown",
        [".csv"] = "text/csv",
        [".json"] = "application/json",
        [".zip"] = "application/zip"
    };

    public static string? FromFileName(string fileName) =>
        ByExtension.GetValueOrDefault(Path.GetExtension(fileName).ToLowerInvariant());

    // Only raster images are ever shown inline; svg and html are not accepted at all.
    public static bool IsImage(string contentType) => contentType is "image/png" or "image/jpeg" or "image/gif" or "image/webp";

    public static bool IsText(string contentType) => contentType is "text/plain" or "text/markdown" or "text/csv" or "application/json";

    // The file's first bytes must match what its extension claims.
    public static bool LooksValid(string contentType, byte[] data)
    {
        static bool Starts(byte[] d, params byte[] prefix) => d.Length >= prefix.Length && d.AsSpan(0, prefix.Length).SequenceEqual(prefix);

        return contentType switch
        {
            "image/png" => Starts(data, 0x89, 0x50, 0x4E, 0x47),
            "image/jpeg" => Starts(data, 0xFF, 0xD8, 0xFF),
            "image/gif" => Starts(data, (byte)'G', (byte)'I', (byte)'F', (byte)'8'),
            "image/webp" => data.Length >= 12 && Starts(data, (byte)'R', (byte)'I', (byte)'F', (byte)'F') && data.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            "application/pdf" => Starts(data, (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-'),
            "application/zip" => Starts(data, 0x50, 0x4B),
            _ when IsText(contentType) => data.Length > 0 && !data.AsSpan().Contains((byte)0),
            _ => false
        };
    }

    // Returns an English translation key, or null when the file is acceptable.
    public static string? Validate(string fileName, byte[] data, out string contentType)
    {
        contentType = FromFileName(fileName) ?? string.Empty;
        if (contentType.Length == 0) return "This file type isn't allowed.";
        if (data.Length == 0) return "The file is empty.";
        if (data.Length > MaxBytes) return "The file is larger than 10 MB.";
        return LooksValid(contentType, data) ? null : "File content does not match its type.";
    }

    // Keeps only the name part and drops control characters, so it is safe in a header or a page.
    public static string SafeName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length > 150) name = name[^150..];
        return name.Length == 0 ? "file" : name;
    }

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB"
    };
}
