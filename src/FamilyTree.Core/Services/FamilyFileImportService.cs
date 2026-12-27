using System.Text.Json;
using System.Text.Json.Serialization;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

/// <summary>A family a file can be added to. <c>Mine</c> is the one the super-user belongs to.</summary>
public sealed record ImportTarget(Guid FamilyId, string Name, int People, bool Mine);

/// <summary>What adding a file would do. Nothing is saved by looking.</summary>
public sealed record FileImportPreview(
    List<string> New, List<string> AlreadyThere, int NewLinks, int LinksAlreadyThere,
    List<string> LeftOut, List<string> ToCheck);

/// <summary>What was added, so that it can be taken back.</summary>
public sealed record FileImportResult(List<Guid> People, List<Guid> Links, List<string> Refused);

/// <summary>
/// Adds a family file to the tree (2026-12-27), for one relative's spreadsheet turned into a file by
/// hand. The super-user only. It only adds: nobody already there is changed, matched people are
/// reused, and running it again adds just what is missing. Every save goes through
/// <see cref="PersonService"/> and <see cref="RelationshipService"/>, so their rules apply.
/// The general bulk import stays off (docs/FutureFeatures/bulk-import-deactivated.md).
/// </summary>
public interface IFamilyFileImportService
{
    Task<ServiceResponse<List<ImportTarget>>> GetTargetsAsync(CancellationToken ct = default);
    /// <summary>A null family means a new, empty one.</summary>
    Task<ServiceResponse<FileImportPreview>> PreviewAsync(string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default);
    Task<ServiceResponse<FileImportResult>> ApplyAsync(string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default);
    Task<ServiceResponse> UndoAsync(FileImportResult added, CancellationToken ct = default);
}

public class FamilyFileImportService(
    IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, IAuditLogService auditLog,
    ILoggerFactory loggers) : IFamilyFileImportService
{
    public const int MaxPeople = 1000;
    private const int BirthYearSlack = 2;
    private const string NotAllowed = "Only the super-user can import a family file.";

    // The layout export's format, with a few optional extras.
    private sealed record FilePerson(
        Guid Id, string? FirstName, string? LastName, DateOnly? BirthDate, DatePrecision BirthDatePrecision,
        DateOnly? DeathDate, DatePrecision DeathDatePrecision, bool HasDied, List<string>? Aliases);
    private sealed record FileLink(Guid PersonAId, Guid PersonBId, RelationshipType Type, DateOnly? EndDate, bool IsEnded, string? Check);
    private sealed record FileData(List<FilePerson>? People, List<FileLink>? Relationships);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed class Plan
    {
        public Guid? FamilyId;
        public readonly List<FilePerson> New = [];
        public readonly Dictionary<Guid, Guid> Matched = [];   // file id → person on the tree
        public readonly List<FileLink> Links = [];
        public int LinksThere;
        public readonly List<string> There = [], LeftOut = [], ToCheck = [];
    }

    public async Task<ServiceResponse<List<ImportTarget>>> GetTargetsAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<ImportTarget>>.Fail(NotAllowed);

        await using var ctx = await dbFactory.CreateDbContextAsync(ct);
        var own = await ctx.Users.Where(u => u.Id == currentUser.UserId).Select(u => u.PersonId).FirstOrDefaultAsync(ct);
        var mine = own is null ? null : await ctx.People.Where(p => p.Id == own).Select(p => p.FamilyId).FirstOrDefaultAsync(ct);
        var families = await ctx.Families.OrderBy(f => f.CreatedAt)
            .Select(f => new { f.Id, f.Name, People = ctx.People.Count(p => p.FamilyId == f.Id) }).ToListAsync(ct);
        return ServiceResponse<List<ImportTarget>>.Ok([.. families.Select(f => new ImportTarget(f.Id, f.Name, f.People, f.Id == mine))]);
    }

    public async Task<ServiceResponse<FileImportPreview>> PreviewAsync(
        string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default)
    {
        var (plan, error) = await PlanAsync(json, familyId, includeUnconfirmed, ct);
        return plan is null
            ? ServiceResponse<FileImportPreview>.Fail(error!)
            : ServiceResponse<FileImportPreview>.Ok(new([.. plan.New.Select(Name)], plan.There, plan.Links.Count, plan.LinksThere, plan.LeftOut, plan.ToCheck));
    }

    public async Task<ServiceResponse<FileImportResult>> ApplyAsync(
        string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default)
    {
        var (plan, error) = await PlanAsync(json, familyId, includeUnconfirmed, ct);
        if (plan is null) return ServiceResponse<FileImportResult>.Fail(error!);

        if (plan.FamilyId is null)
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var family = new Family { Id = Guid.NewGuid(), Name = $"Import trial {DateTime.UtcNow:yyyy-MM-dd HH:mm}", CreatedAt = DateTime.UtcNow };
            ctx.Families.Add(family);
            await ctx.SaveChangesAsync(ct);
            plan.FamilyId = family.Id;
        }

        var (people, links) = Writers(plan.FamilyId.Value);
        var result = new FileImportResult([], [], []);
        var ids = new Dictionary<Guid, Guid>(plan.Matched);
        var names = new Dictionary<Guid, string>();

        foreach (var p in plan.New)
        {
            var saved = await people.CreateAsync(new PersonUpsertDto
            {
                FirstName = p.FirstName!, LastName = p.LastName!,
                BirthDate = p.BirthDate, BirthDatePrecision = p.BirthDatePrecision,
                DeathDate = p.DeathDate, DeathDatePrecision = p.DeathDatePrecision, HasDied = p.HasDied,
            }, ct);
            if (!saved.Success) { result.Refused.Add($"{Name(p)}: {saved.Message}"); continue; }
            ids[p.Id] = saved.Data!.Id;
            result.People.Add(saved.Data.Id);
        }

        // Parents first, so that the rules judge a marriage or sibling link knowing who is whose.
        foreach (var l in plan.Links.OrderBy(l => l.Type == RelationshipType.Parent ? 0 : 1))
        {
            if (!ids.TryGetValue(l.PersonAId, out var a) || !ids.TryGetValue(l.PersonBId, out var b)) continue;
            var saved = await links.CreateAsync(new RelationshipUpsertDto
            {
                PersonAId = a, PersonBId = b, Type = l.Type, EndDate = l.EndDate, IsEnded = l.IsEnded,
            }, ct);
            if (saved.Success) result.Links.Add(saved.Data!.Id);
            else result.Refused.Add($"{l.Type} link: {saved.Message}");
        }

        _ = auditLog.LogAsync("Import", "FamilyFile", plan.FamilyId,
            newValue: $"{result.People.Count} people, {result.Links.Count} links", userId: currentUser.UserId);
        return ServiceResponse<FileImportResult>.Ok(result);
    }

    public async Task<ServiceResponse> UndoAsync(FileImportResult added, CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(NotAllowed);

        Guid? familyId;
        await using (var ctx = await dbFactory.CreateDbContextAsync(ct))
        {
            var first = added.People.FirstOrDefault();
            familyId = added.People.Count > 0
                ? await ctx.People.Where(p => p.Id == first).Select(p => p.FamilyId).FirstOrDefaultAsync(ct)
                : await (from r in ctx.Relationships where added.Links.Contains(r.Id)
                         join p in ctx.People on r.PersonAId equals p.Id select p.FamilyId).FirstOrDefaultAsync(ct);
        }
        if (familyId is null) return ServiceResponse.Ok();

        var (people, links) = Writers(familyId.Value);
        var failed = 0;
        foreach (var id in added.Links)
            if (!(await links.DeleteAsync(id, ct)).Success) failed++;
        foreach (var id in added.People)
            if (!(await people.DeleteAsync(id, ct)).Success) failed++;
        return failed == 0 ? ServiceResponse.Ok() : ServiceResponse.Fail($"{failed} couldn't be removed. Check Admin, Audit log.");
    }

    // The same services the site saves with, held to one family.
    private (PersonService People, RelationshipService Links) Writers(Guid familyId)
    {
        var user = new ImportingUser(currentUser.UserId, familyId);
        return (new PersonService(dbFactory, loggers.CreateLogger<PersonService>(), auditLog, user),
                new RelationshipService(dbFactory, loggers.CreateLogger<RelationshipService>(), auditLog, user));
    }

    private sealed record ImportingUser(Guid? UserId, Guid? FamilyId) : ICurrentUserService
    {
        public string? Email => null;
        public bool IsSuperUser => false;
        public bool IsAdmin => true;
        public bool IsEditor => false;
    }

    private static string Name(FilePerson p) => $"{p.FirstName} {p.LastName}".Trim();

    private static string Key(string name) => string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private async Task<(Plan? Plan, string? Error)> PlanAsync(string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct)
    {
        if (!currentUser.IsSuperUser) return (null, NotAllowed);

        FileData? file;
        try { file = JsonSerializer.Deserialize<FileData>(json, Json); }
        catch (JsonException) { return (null, "That isn't a family file."); }
        if (file?.People is not { Count: > 0 } || file.Relationships is null) return (null, "That isn't a family file.");
        if (file.People.Count > MaxPeople) return (null, $"A file can hold up to {MaxPeople} people.");
        if (file.People.Any(p => string.IsNullOrWhiteSpace(p.FirstName) || string.IsNullOrWhiteSpace(p.LastName))
            || file.People.Select(p => p.Id).Distinct().Count() != file.People.Count)
            return (null, "Everyone in the file needs their own id, a first name and a last name.");

        var plan = new Plan();
        await using var ctx = await dbFactory.CreateDbContextAsync(ct);
        List<Person> tree = [];
        List<Relationship> treeLinks = [];
        if (familyId is not null)
        {
            if (!await ctx.Families.AnyAsync(f => f.Id == familyId, ct)) return (null, "That family wasn't found.");
            plan.FamilyId = familyId;
            tree = await ctx.People.AsNoTracking().Where(p => p.FamilyId == plan.FamilyId).ToListAsync(ct);
            var ids = ctx.People.Where(p => p.FamilyId == plan.FamilyId).Select(p => p.Id);
            treeLinks = await ctx.Relationships.AsNoTracking()
                .Where(r => ids.Contains(r.PersonAId) && ids.Contains(r.PersonBId)).ToListAsync(ct);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var byName = tree.ToLookup(p => Key($"{p.FirstName} {p.LastName}"));
        var taken = new HashSet<Guid>();
        var unsure = new HashSet<Guid>();

        // Whoever has a birth year claims their match first: it tells namesakes apart.
        foreach (var raw in file.People.OrderBy(p => p.BirthDate is null))
        {
            var p = raw;
            var matches = new[] { Name(p) }.Concat(p.Aliases ?? []).SelectMany(n => byName[Key(n)]).Distinct()
                .Where(t => !taken.Contains(t.Id))
                .Where(t => p.BirthDate is not { } born || t.BirthDate is not { } theirs || Math.Abs(born.Year - theirs.Year) <= BirthYearSlack)
                .ToList();
            if (matches.Count > 1)
            {
                var exact = matches.Where(t => t.BirthDate?.Year == p.BirthDate?.Year).ToList();
                if (exact.Count == 1) matches = exact;
            }
            if (matches.Count > 1)
            {
                unsure.Add(p.Id);
                plan.LeftOut.Add($"{Name(p)}: more than one person on the tree could be them.");
                continue;
            }
            if (matches is [var found])
            {
                taken.Add(found.Id);
                plan.Matched[p.Id] = found.Id;
                var as_ = $"{found.FirstName} {found.LastName}";
                plan.There.Add(Key(as_) == Key(Name(p)) ? as_ : $"{Name(p)} (on the tree as {as_})");
                if (p.BirthDate is { } born && found.BirthDate is { } theirs && born.Year != theirs.Year)
                    plan.ToCheck.Add($"{as_}: born {born.Year} in the file, {theirs.Year} on the tree. The tree's stays.");
                continue;
            }

            // An impossible date is left out rather than the person.
            var death = KnownDate.Of(p.DeathDate, p.DeathDatePrecision);
            if (PlausibilityRules.CheckRecordedDates(KnownDate.Of(p.BirthDate, p.BirthDatePrecision), death, today)
                    .FirstOrDefault(f => f.Severity == PlausibilitySeverity.Error) is { } wrong)
            {
                plan.ToCheck.Add($"{Name(p)}: added without a death date. {wrong.Message}");
                p = p with { DeathDate = null, DeathDatePrecision = default, HasDied = true };
            }
            if (p.BirthDate is { Year: var y } && tree.Any(t => t.BirthDate?.Year == y && Key(t.FirstName) == Key(p.FirstName!)))
                plan.ToCheck.Add($"{Name(p)} may already be on the tree under another last name.");
            plan.New.Add(p);
        }

        var known = plan.New.ToDictionary(p => p.Id, p => p.Id);
        foreach (var (f, t) in plan.Matched) known[f] = t;
        var names = file.People.ToDictionary(p => p.Id, Name);
        var have = treeLinks.Select(r => LinkKey(r.Type, r.PersonAId, r.PersonBId)).ToHashSet();
        var parents = treeLinks.Where(r => r.Type == RelationshipType.Parent)
            .GroupBy(r => r.PersonBId).ToDictionary(g => g.Key, g => g.Count());

        foreach (var l in file.Relationships)
        {
            if (!known.TryGetValue(l.PersonAId, out var a) || !known.TryGetValue(l.PersonBId, out var b))
            {
                if (!unsure.Contains(l.PersonAId) && !unsure.Contains(l.PersonBId))
                    return (null, "A link in the file names someone who isn't in it.");
                continue;
            }
            var says = $"{names[l.PersonAId]} and {names[l.PersonBId]}";
            if (have.Contains(LinkKey(l.Type, a, b))) { plan.LinksThere++; continue; }
            if (l.Check is { Length: > 0 })
            {
                if (!includeUnconfirmed) { plan.LeftOut.Add($"{says}: not confirmed. {l.Check}"); continue; }
                plan.ToCheck.Add($"{says}: {l.Check}");
            }
            if (l.Type == RelationshipType.Parent)
            {
                if (have.Contains(LinkKey(l.Type, b, a)) || parents.GetValueOrDefault(b) >= 2)
                {
                    plan.LeftOut.Add($"{names[l.PersonAId]} as parent of {names[l.PersonBId]}: the tree says otherwise.");
                    continue;
                }
                parents[b] = parents.GetValueOrDefault(b) + 1;
            }
            have.Add(LinkKey(l.Type, a, b));
            plan.Links.Add(l);
        }

        // What the Data check would say afterwards that it doesn't say now.
        var after = tree.Concat(plan.New.Select(p => new Person
        {
            Id = p.Id, FirstName = p.FirstName!, LastName = p.LastName!, HasDied = p.HasDied,
            BirthDate = p.BirthDate, BirthDatePrecision = p.BirthDatePrecision,
            DeathDate = p.DeathDate, DeathDatePrecision = p.DeathDatePrecision,
        })).ToList();
        var afterLinks = treeLinks.Concat(plan.Links.Select(l => new Relationship
        {
            Id = Guid.NewGuid(), PersonAId = known[l.PersonAId], PersonBId = known[l.PersonBId],
            Type = l.Type, EndDate = l.EndDate, IsEnded = l.IsEnded,
        })).ToList();
        var already = DataCheckRules.Find(tree, treeLinks, today).Select(f => f.Message).ToHashSet();
        plan.ToCheck.AddRange(DataCheckRules.Find(after, afterLinks, today).Select(f => f.Message).Where(m => !already.Contains(m)));

        return (plan, null);
    }

    private static (RelationshipType, Guid, Guid) LinkKey(RelationshipType type, Guid a, Guid b) =>
        type == RelationshipType.Parent || a.CompareTo(b) < 0 ? (type, a, b) : (type, b, a);
}
