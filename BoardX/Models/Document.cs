namespace BoardX.Models;

public class Document
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }

    public int FolderId { get; set; }
    public DocFolder Folder { get; set; } = null!;

    public DocumentBlob? Blob { get; set; }

    public ICollection<KanbanTask> Tasks { get; set; } = [];

    public bool IsMarkdown => ContentType == DocumentTypes.Markdown;
    public bool IsPdf => ContentType == DocumentTypes.Pdf;
}

public class DocumentBlob
{
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public byte[] Data { get; set; } = [];
}

public static class DocumentTypes
{
    public const string Markdown = "text/markdown";
    public const string Pdf = "application/pdf";
    public const long MaxBytes = 10 * 1024 * 1024;

    public static string? FromFileName(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".md" or ".markdown" => Markdown,
        ".pdf" => Pdf,
        _ => null
    };

    public static bool LooksValid(string contentType, byte[] data) => contentType switch
    {
        Pdf => data.Length >= 5 && data[0] == '%' && data[1] == 'P' && data[2] == 'D' && data[3] == 'F' && data[4] == '-',
        Markdown => !data.AsSpan().Contains((byte)0),
        _ => false
    };
}
