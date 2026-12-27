using System.Text.Json;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public sealed record SavedLayoutDto(Guid Id, IReadOnlyDictionary<Guid, double> Places, double Score, double ShownScore, DateTime CreatedAt);

/// <summary>Better drawings found in the background. A family's own only; the super-user's tree
/// spans every family and has its own.</summary>
public interface ISavedLayoutService
{
    /// <summary>The newest one, or null when none has been found.</summary>
    Task<ServiceResponse<SavedLayoutDto?>> GetLatestAsync(CancellationToken ct = default);
    /// <summary>The one a viewer chose, or null when it is no longer kept.</summary>
    Task<ServiceResponse<SavedLayoutDto?>> GetAsync(Guid id, CancellationToken ct = default);
    /// <summary>Keeps a new one, and forgets all but the newest few.</summary>
    Task<ServiceResponse<Guid>> SaveAsync(IReadOnlyDictionary<Guid, double> places, double score, double shownScore, CancellationToken ct = default);
}

public class SavedLayoutService(
    IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<SavedLayoutService> logger) : ISavedLayoutService
{
    public const int KeptPerTree = 10;

    // Neither a family nor the super-user: nothing, rather than the super-user's.
    private bool Nobody => !currentUser.IsSuperUser && currentUser.FamilyId is null;
    private Guid? Tree => currentUser.IsSuperUser ? null : currentUser.FamilyId;

    public Task<ServiceResponse<SavedLayoutDto?>> GetLatestAsync(CancellationToken ct = default) => ReadAsync(null, ct);

    public Task<ServiceResponse<SavedLayoutDto?>> GetAsync(Guid id, CancellationToken ct = default) => ReadAsync(id, ct);

    private async Task<ServiceResponse<SavedLayoutDto?>> ReadAsync(Guid? id, CancellationToken ct)
    {
        if (Nobody) return ServiceResponse<SavedLayoutDto?>.Ok(null);
        try
        {
            var tree = Tree;
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var row = await ctx.SavedLayouts.AsNoTracking()
                .Where(l => l.FamilyId == tree && (id == null || l.Id == id))
                .OrderByDescending(l => l.CreatedAt).FirstOrDefaultAsync(ct);
            return ServiceResponse<SavedLayoutDto?>.Ok(row is null ? null : new SavedLayoutDto(
                row.Id, JsonSerializer.Deserialize<Dictionary<Guid, double>>(row.Places) ?? [], row.Score, row.ShownScore, row.CreatedAt));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error reading a saved layout.");
            return ServiceResponse<SavedLayoutDto?>.Fail("The saved layout couldn't be loaded.");
        }
    }

    public async Task<ServiceResponse<Guid>> SaveAsync(
        IReadOnlyDictionary<Guid, double> places, double score, double shownScore, CancellationToken ct = default)
    {
        if (Nobody) return ServiceResponse<Guid>.Fail("You need to belong to a family first.");
        try
        {
            var tree = Tree;
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var layout = new SavedLayout
            {
                Id = Guid.NewGuid(), FamilyId = tree, Places = JsonSerializer.Serialize(places),
                Score = score, ShownScore = shownScore, CreatedAt = DateTime.UtcNow,
            };
            var old = await ctx.SavedLayouts.Where(l => l.FamilyId == tree)
                .OrderByDescending(l => l.CreatedAt).Skip(KeptPerTree - 1).ToListAsync(ct);
            ctx.SavedLayouts.RemoveRange(old);
            ctx.SavedLayouts.Add(layout);
            await ctx.SaveChangesAsync(ct);
            return ServiceResponse<Guid>.Ok(layout.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error saving a layout.");
            return ServiceResponse<Guid>.Fail("The layout couldn't be saved.");
        }
    }
}
