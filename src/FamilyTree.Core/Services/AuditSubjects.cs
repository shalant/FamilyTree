using FamilyTree.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.Core.Services;

/// <summary>
/// Names for the things audit rows point at. An audit row holds only an ID, so the Admin screens
/// showed fragments like "1ffa9efc…" and nobody could tell who had been changed (2026-11-28).
/// An ID with nothing left to name (a row deleted outright) is simply absent from the result.
/// </summary>
internal static class AuditSubjects
{
    /// <param name="allFamilies">Super-user only. Otherwise only <paramref name="familyId"/>'s own are named.</param>
    public static async Task<Dictionary<Guid, string>> NamesAsync(
        AppDbContext ctx, IEnumerable<Guid?> entityIds, bool allFamilies, Guid? familyId, CancellationToken ct = default)
    {
        var ids = entityIds.OfType<Guid>().Distinct().ToList();
        var names = new Dictionary<Guid, string>();
        if (ids.Count == 0 || (!allFamilies && familyId is null)) return names;

        // Deleted people and links are still named: deleting is often the entry being looked up.
        var people = ctx.People.IgnoreQueryFilters().AsNoTracking()
            .Where(p => allFamilies || p.FamilyId == familyId);

        foreach (var p in await people.Where(p => ids.Contains(p.Id))
                     .Select(p => new { p.Id, p.FirstName, p.LastName }).ToListAsync(ct))
            names[p.Id] = Full(p.FirstName, p.LastName);

        var links = await ctx.Relationships.IgnoreQueryFilters().AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.PersonAId, r.PersonBId, r.Type })
            .ToListAsync(ct);

        var media = await ctx.Media.IgnoreQueryFilters().AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.PersonId })
            .ToListAsync(ct);

        var personIds = links.SelectMany(r => new[] { r.PersonAId, r.PersonBId })
            .Concat(media.Select(m => m.PersonId))
            .Distinct().ToList();
        var linked = await people.Where(p => personIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => Full(p.FirstName, p.LastName), ct);

        foreach (var r in links)
            if (linked.TryGetValue(r.PersonAId, out var a) && linked.TryGetValue(r.PersonBId, out var b))
                names[r.Id] = $"{a} and {b} ({r.Type})";

        foreach (var m in media)
            if (linked.TryGetValue(m.PersonId, out var owner))
                names[m.Id] = $"File for {owner}";

        // A story about someone not on the tree has no family to check, so only the super-user sees it.
        foreach (var s in await ctx.Stories.IgnoreQueryFilters().AsNoTracking()
                     .Where(s => ids.Contains(s.Id) &&
                                 (allFamilies || (s.PersonId != null && people.Any(p => p.Id == s.PersonId))))
                     .Select(s => new { s.Id, s.Title }).ToListAsync(ct))
            names[s.Id] = s.Title;

        foreach (var i in await ctx.StoryInvites.IgnoreQueryFilters().AsNoTracking()
                     .Where(i => ids.Contains(i.Id) &&
                                 (allFamilies || (i.PersonId != null && people.Any(p => p.Id == i.PersonId))))
                     .Select(i => new
                     {
                         i.Id,
                         First = i.Person != null ? i.Person.FirstName : null,
                         Last = i.Person != null ? i.Person.LastName : null,
                         i.UnlinkedPersonName
                     }).ToListAsync(ct))
        {
            var about = i.First is null ? i.UnlinkedPersonName : Full(i.First, i.Last);
            if (!string.IsNullOrWhiteSpace(about)) names[i.Id] = $"About {about}";
        }

        foreach (var u in await ctx.AppUsers.AsNoTracking()
                     .Where(u => ids.Contains(u.Id) &&
                                 (allFamilies || ctx.UserFamilies.Any(f => f.UserId == u.Id && f.FamilyId == familyId)))
                     .Select(u => new { u.Id, u.DisplayName, u.Email }).ToListAsync(ct))
        {
            var label = string.IsNullOrWhiteSpace(u.DisplayName) ? u.Email : u.DisplayName;
            if (!string.IsNullOrWhiteSpace(label)) names[u.Id] = label;
        }

        return names;
    }

    private static string Full(string? first, string? last) => $"{first} {last}".Trim();
}
