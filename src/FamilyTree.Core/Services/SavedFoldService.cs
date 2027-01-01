using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.Core.Services;

/// <summary>Keeps each person's folded branches. Only <c>FoldAdvisor</c> calls it, always for the
/// signed-in viewer's own person, and it holds ids alone.</summary>
public interface ISavedFoldService
{
    /// <summary>The saved choice, or null when there is none for this tree. Synchronous: the canvas
    /// needs it before its first drawing.</summary>
    IReadOnlyList<Guid>? Get(Guid personId, string layout, string treeKey);
    Task SaveAsync(Guid personId, string layout, string treeKey, IReadOnlyList<Guid> heads);
}

public class SavedFoldService(IDbContextFactory<AppDbContext> dbFactory) : ISavedFoldService
{
    public IReadOnlyList<Guid>? Get(Guid personId, string layout, string treeKey)
    {
        using var db = dbFactory.CreateDbContext();
        var row = db.SavedFolds.AsNoTracking()
            .FirstOrDefault(f => f.PersonId == personId && f.Layout == layout && f.TreeKey == treeKey);
        return row is null ? null : [.. row.Heads.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse)];
    }

    public async Task SaveAsync(Guid personId, string layout, string treeKey, IReadOnlyList<Guid> heads)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var row = await db.SavedFolds.FindAsync(personId, layout);
        if (row is null) db.SavedFolds.Add(row = new SavedFold { PersonId = personId, Layout = layout });
        (row.TreeKey, row.Heads) = (treeKey, string.Join(',', heads));
        await db.SaveChangesAsync();
    }
}
