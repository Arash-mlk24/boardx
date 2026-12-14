using BoardX.Data;
using BoardX.Helpers;
using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Services;

public record SavedViewResult(bool Success, string? Error)
{
    public static SavedViewResult Ok() => new(true, null);
    public static SavedViewResult Fail(string error) => new(false, error);
}

// Views belong to one person; every method works on the acting user's own rows only.
public class SavedViewService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<List<SavedView>> ListAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.SavedViews.Where(v => v.UserId == userId).OrderBy(v => v.Name).ToListAsync();
    }

    // Saving under a name you already use replaces that view's filters.
    public async Task<SavedViewResult> SaveAsync(int userId, string name, BoardFilter filter)
    {
        name = BoardFilter.CleanName(name);
        if (name.Length == 0) return SavedViewResult.Fail("Give the view a name.");
        if (filter.IsEmpty) return SavedViewResult.Fail("Set a filter or grouping first.");

        await using var db = await factory.CreateDbContextAsync();
        if (!await db.Users.AnyAsync(u => u.Id == userId)) return SavedViewResult.Fail("User not found.");

        var existing = await db.SavedViews.FirstOrDefaultAsync(v => v.UserId == userId && v.Name == name);
        if (existing is null)
        {
            if (await db.SavedViews.CountAsync(v => v.UserId == userId) >= BoardFilter.MaxPerUser)
                return SavedViewResult.Fail("You can keep up to 20 views. Delete one first.");
            db.SavedViews.Add(new SavedView { UserId = userId, Name = name, Filters = filter.ToJson() });
        }
        else
        {
            existing.Filters = filter.ToJson();
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
        return SavedViewResult.Ok();
    }

    public async Task DeleteAsync(int userId, int viewId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.SavedViews.Where(v => v.Id == viewId && v.UserId == userId).ExecuteDeleteAsync();
    }
}
