using System.Text.Json;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.Core.Services;

// What a save is about to change, as old and new values for the audit log (2026-12-16).
// Until then an update logged only "Update Person X", so a wrong edit couldn't be seen or
// put back; that mattered before anyone but an Admin could edit other people's records.
// Read from the change tracker just before SaveChanges, so whatever a service changes
// (fields, links added or removed, marriage end dates following a death date) is caught
// without each service listing it.
public static class AuditChanges
{
    // Bookkeeping, not facts about the family.
    private static readonly HashSet<string> Skipped =
    [
        nameof(Person.UpdatedAt), nameof(Person.UpdatedBy), nameof(Person.CreatedAt), nameof(Person.CreatedBy),
        nameof(Person.RowVersion), nameof(Relationship.DeletedBy),
    ];

    private const int MaxValueLength = 300;

    public sealed record Change(string Old, string New);

    // JSON objects of what changed: old values and new values under the same keys, a blank
    // value standing for "none". Both null when nothing changed.
    public static async Task<(string? Old, string? New)> CaptureAsync(AppDbContext ctx, CancellationToken ct = default)
    {
        ctx.ChangeTracker.DetectChanges();
        var entries = ctx.ChangeTracker.Entries()
            .Where(e => e.Entity is Person or Relationship or LifeEvent or LifeEventPerson
                     && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (entries.Count == 0) return (null, null);

        var ids = entries.Select(e => e.Entity).OfType<Relationship>()
            .SelectMany(r => new[] { r.PersonAId, r.PersonBId })
            .Concat(entries.Select(e => e.Entity).OfType<LifeEventPerson>().Select(t => t.PersonId)).Distinct().ToList();
        var names = await ctx.People.IgnoreQueryFilters().AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.FirstName, p.LastName })
            .ToDictionaryAsync(p => p.Id, p => $"{p.FirstName} {p.LastName}".Trim(), ct);
        // Someone added in this same save isn't in the database yet.
        foreach (var p in ctx.People.Local) names.TryAdd(p.Id, $"{p.FirstName} {p.LastName}".Trim());
        string Name(Guid id) => names.TryGetValue(id, out var n) ? n : id.ToString()[..8];

        var oldValues = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var newValues = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Add(string key, object? before, object? after)
        {
            var (b, a) = (Text(before), Text(after));
            if (b == a) return;
            oldValues[key] = b;
            newValues[key] = a;
        }

        // Not through tag.LifeEvent, which is already null on someone just taken out.
        string EventName(Guid id) => ctx.LifeEvents.Local.FirstOrDefault(x => x.Id == id) is { } x ? Describe(x) : "Event";

        foreach (var e in entries)
        {
            if (e.Entity is Relationship r)
            {
                var link = Describe(r, Name);
                if (e.State == EntityState.Added) Add(link, null, "added");
                else if (e.State == EntityState.Deleted) Add(link, "present", null);
                else if (e.Property(nameof(Relationship.DeletedAt)).IsModified)
                    Add(link, r.DeletedAt is null ? "deleted" : "present", r.DeletedAt is null ? "present" : "deleted");
                else
                    foreach (var p in e.Properties.Where(p => p.IsModified && !Skipped.Contains(p.Metadata.Name)
                                                          && p.Metadata.Name != nameof(Relationship.DeletedAt)))
                        Add($"{link}: {p.Metadata.Name}", p.OriginalValue, p.CurrentValue);
                continue;
            }

            if (e.Entity is LifeEventPerson tag)
            {
                var added = e.State == EntityState.Added;
                Add($"{EventName(tag.LifeEventId)}: {Name(tag.PersonId)}", added ? null : "in it", added ? "in it" : null);
                continue;
            }
            if (e.Entity is LifeEvent life)
            {
                if (e.State == EntityState.Added) Add(Describe(life), null, "added");
                else if (e.Property(nameof(LifeEvent.DeletedAt)).IsModified) Add(Describe(life), "present", "deleted");
                else
                    foreach (var p in e.Properties.Where(p => p.IsModified && !Skipped.Contains(p.Metadata.Name)))
                        Add($"{Describe(life)}: {p.Metadata.Name}", p.OriginalValue, p.CurrentValue);
                continue;
            }

            var person = (Person)e.Entity;
            var prefix = $"{person.FirstName} {person.LastName}".Trim();
            if (e.State != EntityState.Modified)
            {
                Add(prefix, e.State == EntityState.Added ? null : "present", e.State == EntityState.Added ? "added" : null);
                continue;
            }
            foreach (var p in e.Properties.Where(p => p.IsModified && !Skipped.Contains(p.Metadata.Name)))
                Add($"{prefix}: {p.Metadata.Name}", p.OriginalValue, p.CurrentValue);
        }

        if (oldValues.Count == 0) return (null, null);
        return (JsonSerializer.Serialize(oldValues), JsonSerializer.Serialize(newValues));
    }

    // One line per change, for the audit log tab: "Ada Byron: BirthDate: 1815-12-10 → 1815-12-11".
    public static IReadOnlyList<string> Lines(string? oldJson, string? newJson)
    {
        var before = Parse(oldJson);
        var after = Parse(newJson);
        return [.. before.Keys.Union(after.Keys).Order(StringComparer.Ordinal).Select(k =>
            $"{k}: {Shown(before.GetValueOrDefault(k))} → {Shown(after.GetValueOrDefault(k))}")];
    }

    private static Dictionary<string, string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
        catch (JsonException) { return []; }  // a row written before values were recorded, or by hand
    }

    private static string Shown(string? value) => string.IsNullOrEmpty(value) ? "(none)" : value;

    private static string Describe(LifeEvent e) => $"Event \"{LifeEventWords.Title(e.Type, e.Title)}\"";

    private static string Describe(Relationship r, Func<Guid, string> name) => r.Type switch
    {
        RelationshipType.Parent => $"{name(r.PersonAId)} parent of {name(r.PersonBId)}",
        RelationshipType.Adopted => $"{name(r.PersonAId)} adopted {name(r.PersonBId)}",
        RelationshipType.Spouse => $"{name(r.PersonAId)} married to {name(r.PersonBId)}",
        RelationshipType.Sibling => $"{name(r.PersonAId)} sibling of {name(r.PersonBId)}",
        _ => $"{name(r.PersonAId)} {r.Type} {name(r.PersonBId)}",
    };

    private static string Text(object? value)
    {
        var s = value switch
        {
            null => "",
            DateOnly d => d.ToString("yyyy-MM-dd"),
            DateTime dt => dt.ToString("yyyy-MM-dd HH:mm"),
            bool b => b ? "yes" : "no",
            _ => value.ToString() ?? "",
        };
        return s.Length > MaxValueLength ? s[..MaxValueLength] + "…" : s;
    }
}
