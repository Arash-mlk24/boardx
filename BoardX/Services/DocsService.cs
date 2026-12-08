using BoardX.Data;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public class DocsService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<List<DocFolder>> GetFoldersAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.DocFolders
            .Include(f => f.Documents)
            .OrderBy(f => f.Name)
            .ToListAsync();
    }

    public async Task<List<Document>> GetAllDocumentsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Documents
            .Include(d => d.Folder)
            .OrderBy(d => d.Title)
            .ToListAsync();
    }

    public async Task CreateFolderAsync(string name)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.DocFolders.Add(new DocFolder { Name = name });
        await db.SaveChangesAsync();
    }

    public async Task DeleteFolderAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.DocFolders.Where(f => f.Id == id).ExecuteDeleteAsync();
    }

    public async Task<Document> UploadDocumentAsync(int folderId, string fileName, byte[] data)
    {
        var contentType = DocumentTypes.FromFileName(fileName)
            ?? throw new InvalidOperationException("Only .md and .pdf files are supported.");
        if (data.Length == 0 || data.Length > DocumentTypes.MaxBytes)
            throw new InvalidOperationException("File is empty or larger than 10 MB.");
        if (!DocumentTypes.LooksValid(contentType, data))
            throw new InvalidOperationException("File content does not match its type.");

        await using var db = await factory.CreateDbContextAsync();
        var document = new Document
        {
            FolderId = folderId,
            Title = Path.GetFileNameWithoutExtension(fileName),
            FileName = Path.GetFileName(fileName),
            ContentType = contentType,
            Size = data.Length,
            Blob = new DocumentBlob { Data = data }
        };
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        return document;
    }

    public async Task RenameDocumentAsync(int id, string title)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Documents
            .Where(d => d.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Title, title));
    }

    public async Task<byte[]?> GetDataAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.DocumentBlobs.Where(b => b.DocumentId == id).Select(b => b.Data).FirstOrDefaultAsync();
    }

    public async Task<(Document Document, byte[] Data)?> GetFileAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var document = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        if (document is null) return null;
        var data = await db.DocumentBlobs.Where(b => b.DocumentId == id).Select(b => b.Data).FirstOrDefaultAsync() ?? [];
        return (document, data);
    }

    public async Task DeleteDocumentAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Documents.Where(d => d.Id == id).ExecuteDeleteAsync();
    }
}
