namespace BoardX.Models;

public class DocFolder
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<Document> Documents { get; set; } = [];
}
