using System.Text.Json;
using System.Text.Json.Serialization;
using FamilyTree.Core.Data;
using FamilyTree.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class LayoutExportService(
    IDbContextFactory<AppDbContext> dbFactory,
    ICurrentUserService currentUser,
    ILogger<LayoutExportService> logger) : ILayoutExportService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<ServiceResponse<string>> ExportAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser)
            return ServiceResponse<string>.Fail("Only the super-user can export the tree for layout testing.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var me = await ctx.Users.AsNoTracking().Where(u => u.Id == currentUser.UserId)
                .Select(u => new { u.PersonId, u.FocusPersonId }).FirstOrDefaultAsync(ct);
            var familyId = me?.PersonId is { } own
                ? await ctx.People.Where(p => p.Id == own).Select(p => p.FamilyId).FirstOrDefaultAsync(ct)
                : null;
            // One family, as a relative sees it, though the super-user's own tree spans them all.
            if (familyId is null)
                return ServiceResponse<string>.Fail("Your account isn't linked to anyone on a tree, so there is no family to export.");

            // The default query filters leave out deleted people and links, as the tree does.
            // Only what the layout reads is selected: no places, notes, photos or emails.
            var people = await ctx.People.AsNoTracking().Where(p => p.FamilyId == familyId)
                .OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id)
                .Select(p => new { p.Id, p.FirstName, p.LastName, p.BirthDate })
                .ToListAsync(ct);
            var ids = ctx.People.Where(p => p.FamilyId == familyId).Select(p => p.Id);
            var relationships = await ctx.Relationships.AsNoTracking()
                .Where(r => ids.Contains(r.PersonAId) && ids.Contains(r.PersonBId))
                .OrderBy(r => r.PersonAId).ThenBy(r => r.PersonBId).ThenBy(r => r.Type)
                .Select(r => new { r.PersonAId, r.PersonBId, r.Type, r.EndDate, r.IsEnded })
                .ToListAsync(ct);

            var focus = people.Any(p => p.Id == me!.FocusPersonId) ? me!.FocusPersonId : me!.PersonId;
            return ServiceResponse<string>.Ok(JsonSerializer.Serialize(
                new { focus, anchor = me.PersonId, people, relationships }, Json));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error exporting the tree for layout testing.");
            return ServiceResponse<string>.Fail("The tree couldn't be exported.");
        }
    }
}
