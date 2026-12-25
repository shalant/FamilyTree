using System.Text;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.Core.Services;

public class GedcomExportService : IGedcomExportService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;

    public GedcomExportService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
    }

    public async Task<string> ExportAsync(CancellationToken ct = default)
    {
        await using var ctx = await _dbFactory.CreateDbContextAsync(ct);
        var familyId = _currentUser.FamilyId;
        var isSuperUser = _currentUser.IsSuperUser;

        var people = await ctx.People
            .Where(p => isSuperUser || (familyId != null && p.FamilyId == familyId))
            .AsNoTracking()
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .ToListAsync(ct);

        var personIds = people.Select(p => p.Id).ToHashSet();

        var rels = await ctx.Relationships
            .Where(r => personIds.Contains(r.PersonAId) && personIds.Contains(r.PersonBId))
            .AsNoTracking()
            .ToListAsync(ct);

        var events = await ctx.LifeEvents
            .Where(e => isSuperUser || (familyId != null && e.FamilyId == familyId))
            .Include(e => e.People)
            .AsNoTracking()
            .OrderBy(e => e.Date ?? e.EndDate).ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

        return Build(people, rels, events);
    }

    private static string Build(List<Person> people, List<Relationship> rels, List<LifeEvent> events)
    {
        var sb = new StringBuilder();

        // Stable GEDCOM IDs
        var indiId = new Dictionary<Guid, string>();
        for (int i = 0; i < people.Count; i++)
            indiId[people[i].Id] = $"@I{i + 1}@";

        var spouseRels = rels.Where(r => r.Type == RelationshipType.Spouse).ToList();
        var parentRels = rels.Where(r => r.Type is RelationshipType.Parent or RelationshipType.Adopted).ToList();

        // Build FAM records
        var famList  = new List<FamRecord>();
        var coupleFam = new Dictionary<string, FamRecord>();
        var soloFam   = new Dictionary<Guid, FamRecord>();
        int fc = 1;

        foreach (var r in spouseRels)
        {
            var key = CoupleKey(r.PersonAId, r.PersonBId);
            if (!coupleFam.ContainsKey(key))
            {
                var fam = new FamRecord($"@F{fc++}@", r.PersonAId, r.PersonBId,
                                        KnownDate.Of(r.StartDate, r.StartDatePrecision), KnownDate.Of(r.EndDate, r.EndDatePrecision),
                                        r.IsEnded || r.EndDate.HasValue);
                coupleFam[key] = fam;
                famList.Add(fam);
            }
        }

        // parent ID → set of child IDs (for co-parent matching)
        var childrenOf = parentRels
            .GroupBy(r => r.PersonAId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.PersonBId).ToHashSet());

        foreach (var pr in parentRels)
        {
            var parentId = pr.PersonAId;
            var childId  = pr.PersonBId;

            var parentFams = famList
                .Where(f => f.PersonAId == parentId || f.PersonBId == parentId)
                .ToList();

            FamRecord target;

            if (parentFams.Count == 0)
            {
                if (!soloFam.TryGetValue(parentId, out target!))
                {
                    target = new FamRecord($"@F{fc++}@", parentId, null, null, null, false);
                    soloFam[parentId] = target;
                    famList.Add(target);
                }
            }
            else if (parentFams.Count == 1)
            {
                target = parentFams[0];
            }
            else
            {
                // Prefer the FAM where the co-parent is also a parent of this child
                target = parentFams.FirstOrDefault(f =>
                {
                    var otherId = f.PersonAId == parentId ? f.PersonBId : f.PersonAId;
                    return otherId is not null &&
                           childrenOf.TryGetValue(otherId.Value, out var oc) &&
                           oc.Contains(childId);
                })
                // Fall back to the active (no divorce) FAM
                ?? parentFams.FirstOrDefault(f => f.DivorceDate is null)
                ?? parentFams[0];
            }

            target.Children.Add(childId);
        }

        // person → FAMs where they are HUSB/WIFE
        var famsOf = new Dictionary<Guid, List<FamRecord>>();
        foreach (var fam in famList)
        {
            AddToList(famsOf, fam.PersonAId, fam);
            if (fam.PersonBId is not null)
                AddToList(famsOf, fam.PersonBId.Value, fam);
        }

        // person → FAMs where they are a child
        var famcOf = new Dictionary<Guid, List<FamRecord>>();
        foreach (var fam in famList)
            foreach (var cid in fam.Children)
                AddToList(famcOf, cid, fam);

        // ── HEAD ─────────────────────────────────────────────────────────────
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR ArborKin");
        sb.AppendLine("2 VERS 1.0");
        sb.AppendLine("2 NAME ArborKin");
        sb.AppendLine($"1 DATE {DateTime.UtcNow:dd MMM yyyy}".ToUpper());
        sb.AppendLine("1 CHAR UTF-8");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");

        var names = people.ToDictionary(p => p.Id, p => OneLine($"{p.FirstName} {p.LastName}".Trim()));
        var eventsOf = events.SelectMany(e => e.People, (e, t) => (t.PersonId, Event: e)).ToLookup(x => x.PersonId, x => x.Event);

        // ── INDI records ──────────────────────────────────────────────────────
        foreach (var p in people)
        {
            sb.AppendLine($"0 {indiId[p.Id]} INDI");

            var given = string.Join(" ",
                new[] { p.FirstName, p.MiddleName }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(OneLine));

            sb.AppendLine($"1 NAME {given} /{OneLine(p.LastName)}/");
            sb.AppendLine($"2 GIVN {given}");
            sb.AppendLine($"2 SURN {OneLine(p.LastName)}");
            if (!string.IsNullOrWhiteSpace(p.MaidenName))
                sb.AppendLine($"2 _MARN {OneLine(p.MaidenName)}");

            sb.AppendLine($"1 SEX {p.Gender switch { Gender.Male => "M", Gender.Female => "F", _ => "U" }}");

            if (p.BirthDate is not null || !string.IsNullOrWhiteSpace(p.BirthPlace))
            {
                sb.AppendLine("1 BIRT");
                if (p.BirthDate is not null)        sb.AppendLine($"2 DATE {GedDate(new(p.BirthDate.Value, p.BirthDatePrecision))}");
                if (!string.IsNullOrWhiteSpace(p.BirthPlace)) sb.AppendLine($"2 PLAC {OneLine(p.BirthPlace)}");
            }

            if (p.DeathDate is not null || p.HasDied || !string.IsNullOrWhiteSpace(p.DeathPlace))
            {
                // "Y" is GEDCOM for "this happened", with nothing more known.
                sb.AppendLine(p.DeathDate is null && string.IsNullOrWhiteSpace(p.DeathPlace) ? "1 DEAT Y" : "1 DEAT");
                if (p.DeathDate is not null)         sb.AppendLine($"2 DATE {GedDate(new(p.DeathDate.Value, p.DeathDatePrecision))}");
                if (!string.IsNullOrWhiteSpace(p.DeathPlace)) sb.AppendLine($"2 PLAC {OneLine(p.DeathPlace)}");
            }

            foreach (var e in eventsOf[p.Id])
                AppendLifeEvent(sb, e, p, names);

            if (!string.IsNullOrWhiteSpace(p.BiographyNotes))
                AppendNote(sb, 1, p.BiographyNotes);

            if (famsOf.TryGetValue(p.Id, out var myFams))
                foreach (var f in myFams) sb.AppendLine($"1 FAMS {f.Id}");

            if (famcOf.TryGetValue(p.Id, out var myFamc))
                foreach (var f in myFamc) sb.AppendLine($"1 FAMC {f.Id}");
        }

        // ── FAM records ───────────────────────────────────────────────────────
        var byId = people.ToDictionary(p => p.Id);
        foreach (var fam in famList)
        {
            sb.AppendLine($"0 {fam.Id} FAM");

            var a = byId.GetValueOrDefault(fam.PersonAId);
            var b = fam.PersonBId is not null ? byId.GetValueOrDefault(fam.PersonBId.Value) : null;

            if (a is not null && b is not null)
            {
                var (husb, wife) = HusbWife(a, b);
                if (husb is not null) sb.AppendLine($"1 HUSB {indiId[husb.Id]}");
                if (wife is not null) sb.AppendLine($"1 WIFE {indiId[wife.Id]}");
            }
            else if (a is not null)
            {
                sb.AppendLine($"1 {(a.Gender == Gender.Female ? "WIFE" : "HUSB")} {indiId[a.Id]}");
            }

            if (b is not null)
            {
                // Mark as married (date optional)
                sb.AppendLine("1 MARR");
                if (fam.MarriageDate is not null)
                    sb.AppendLine($"2 DATE {GedDate(fam.MarriageDate.Value)}");
            }

            if (fam.Ended)
            {
                sb.AppendLine("1 DIV Y");
                if (fam.DivorceDate is not null)
                    sb.AppendLine($"2 DATE {GedDate(fam.DivorceDate.Value)}");
            }

            foreach (var cid in fam.Children)
                if (indiId.TryGetValue(cid, out var ci))
                    sb.AppendLine($"1 CHIL {ci}");
        }

        sb.AppendLine("0 TRLR");
        return sb.ToString();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // A line break typed into a name or place would start a new GEDCOM record.
    private static string OneLine(string? value) =>
        (value ?? "").ReplaceLineEndings(" ");

    // GEDCOM has its own words for a partly known date: "MAR 1920", "1920", "ABT 1920".
    private static string GedDate(KnownDate known)
    {
        var d = known.Date;
        string[] m = ["JAN","FEB","MAR","APR","MAY","JUN","JUL","AUG","SEP","OCT","NOV","DEC"];
        return known.Kind switch
        {
            DatePrecision.Day => $"{d.Day:D2} {m[d.Month - 1]} {d.Year}",
            DatePrecision.Month => $"{m[d.Month - 1]} {d.Year}",
            DatePrecision.AboutYear => $"ABT {d.Year}",
            _ => $"{d.Year}",
        };
    }

    // Written on each person in it: GEDCOM 5.5.1 has no event shared by several people, so the others
    // are named in the note. A move, service and work use the general EVEN tag, because the nearest
    // standard ones say more than was recorded (IMMI: from abroad; OCCU: the name of a job).
    private static void AppendLifeEvent(StringBuilder sb, LifeEvent e, Person p, Dictionary<Guid, string> names)
    {
        var title = OneLine(e.Title).Trim();
        var tag = (e.Type, p.Gender) switch
        {
            (LifeEventType.Graduation, _) => "GRAD",
            (LifeEventType.BarBatMitzvah, Gender.Male) => "BARM",
            (LifeEventType.BarBatMitzvah, Gender.Female) => "BASM",
            _ => null,
        };
        if (tag is not null)
        {
            sb.AppendLine($"1 {tag}");
            if (title.Length > 0) sb.AppendLine($"2 TYPE {title}");
        }
        else if (e.Type == LifeEventType.Other || title.Length == 0)
        {
            sb.AppendLine("1 EVEN");
            sb.AppendLine($"2 TYPE {LifeEventWords.Title(e.Type, title, p.Gender)}");
        }
        else
        {
            sb.AppendLine($"1 EVEN {title}");
            sb.AppendLine($"2 TYPE {LifeEventWords.Title(e.Type, null, p.Gender)}");
        }

        var (from, to) = (KnownDate.Of(e.Date, e.DatePrecision), KnownDate.Of(e.EndDate, e.EndDatePrecision));
        var date = (from, to) switch
        {
            ({ } a, { } b) => $"FROM {PeriodDate(a)} TO {PeriodDate(b)}",
            ({ } a, null) => GedDate(a),
            (null, { } b) => $"TO {PeriodDate(b)}",
            _ => null,
        };
        if (date is not null) sb.AppendLine($"2 DATE {date}");
        if (!string.IsNullOrWhiteSpace(e.Place)) sb.AppendLine($"2 PLAC {OneLine(e.Place)}");

        var note = new List<string>();
        if (!string.IsNullOrWhiteSpace(e.Notes)) note.Add(e.Notes);
        var others = e.People.Where(t => t.PersonId != p.Id).Select(t => names.GetValueOrDefault(t.PersonId))
            .Where(n => n is not null).Order(StringComparer.Ordinal).ToList();
        if (others.Count > 0) note.Add($"With {string.Join(", ", others)}.");
        if (to is not null && (from?.Kind == DatePrecision.AboutYear || to.Value.Kind == DatePrecision.AboutYear))
            note.Add(from is { } f ? $"Dates as recorded: {f} to {to}." : $"Date as recorded: until {to}.");
        if (note.Count > 0) AppendNote(sb, 2, string.Join("\n", note));
    }

    // ABT isn't allowed inside FROM/TO, so an "about" there is said in the note instead.
    private static string PeriodDate(KnownDate d) =>
        GedDate(d.Kind == DatePrecision.AboutYear ? new KnownDate(d.Date, DatePrecision.Year) : d);

    private static void AppendNote(StringBuilder sb, int level, string text)
    {
        var tag = $"{level} NOTE";
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            // CONT starts a new line in the note; CONC carries on the same one.
            foreach (var chunk in ChunkLine(line))
            {
                sb.AppendLine($"{tag} {chunk}");
                tag = $"{level + 1} CONC";
            }
            tag = $"{level + 1} CONT";
        }
    }

    // Splits only between two characters that aren't spaces, since readers trim the ends of lines,
    // and never inside an emoji.
    private static IEnumerable<string> ChunkLine(string line)
    {
        const int max = 200;
        while (line.Length > max)
        {
            var at = max;
            while (at > 1 && (char.IsWhiteSpace(line[at - 1]) || char.IsWhiteSpace(line[at]) || char.IsLowSurrogate(line[at]))) at--;
            yield return line[..at];
            line = line[at..];
        }
        yield return line;
    }

    private static string CoupleKey(Guid a, Guid b) =>
        a < b ? $"{a}:{b}" : $"{b}:{a}";

    private static (Person? husb, Person? wife) HusbWife(Person a, Person b)
    {
        if (a.Gender == Gender.Male && b.Gender == Gender.Female) return (a, b);
        if (a.Gender == Gender.Female && b.Gender == Gender.Male) return (b, a);
        if (a.Gender == Gender.Male)   return (a, b);
        if (a.Gender == Gender.Female) return (b, a);
        return (a, b);
    }

    private static void AddToList<TKey, TVal>(Dictionary<TKey, List<TVal>> dict, TKey key, TVal val)
        where TKey : notnull
    {
        if (!dict.TryGetValue(key, out var list))
            dict[key] = list = [];
        list.Add(val);
    }

    private sealed class FamRecord(
        string id, Guid personAId, Guid? personBId,
        KnownDate? marriageDate, KnownDate? divorceDate, bool ended)
    {
        public string    Id           { get; } = id;
        public Guid      PersonAId    { get; } = personAId;
        public Guid?     PersonBId    { get; } = personBId;
        public KnownDate? MarriageDate { get; } = marriageDate;
        public KnownDate? DivorceDate  { get; } = divorceDate;
        public bool      Ended        { get; } = ended;
        public HashSet<Guid> Children { get; } = [];
    }
}
