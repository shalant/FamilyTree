using FamilyTree.Shared.DTOs.Person;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>
/// Makes the crossings that can't be avoided easy to read (2026-12-28). Where three large families
/// meet at one couple, some line has to cross another, and heavier penalties in the search changed
/// nothing. So the level line hops over the upright one, and a long line far back in the family is
/// drawn fainter. Worked out from the finished drawing: it moves nobody and no score depends on it.
/// </summary>
public static class LineCrossings
{
    /// <summary>Where one family's level lines pass over another family's upright ones: along its
    /// children's bar, and along its couple line.</summary>
    public sealed record Hops(IReadOnlyList<double> Bar, IReadOnlyList<(double X, double Y)> Couple);

    /// <summary>What a hop's tooltip says: whose line runs across, and whose run down under it.</summary>
    public sealed record Note(double X, double Y, string Across, IReadOnlyList<string> Down);

    private sealed record Crossing(int Over, bool OnCouple, int Under, double X, double Y);

    private const double LongBar = 600;      // about five people wide
    private const double FarBack = 50 * 6.5; // 50 years on the time axis, as TimelineLayoutEngine.CostOfDistance

    /// <summary>One entry per connector, in the same order.</summary>
    public static List<Hops> Compute(FamilyTreeLayout layout)
    {
        var all = Find(layout);
        return [.. layout.Connectors.Select((_, k) => new Hops(
            [.. all.Where(c => c.Over == k && !c.OnCouple).Select(c => c.X).Distinct()],
            [.. all.Where(c => c.Over == k && c.OnCouple).Select(c => (c.X, c.Y)).Distinct()]))];
    }

    /// <summary>One per hop as drawn, so crossings close enough to share a hop share a note.</summary>
    public static List<Note> Notes(FamilyTreeLayout layout)
    {
        var notes = new List<Note>();
        foreach (var line in Find(layout).GroupBy(c => (c.Over, c.Y)))
        {
            List<Crossing> hop = [];
            foreach (var c in line.OrderBy(c => c.X))
            {
                if (hop.Count > 0 && c.X - hop[^1].X >= 2 * ConnectorPaths.HopRadius + 2) Add(hop);
                hop.Add(c);
            }
            Add(hop);
        }
        return notes;

        void Add(List<Crossing> hop)
        {
            notes.Add(new((hop[0].X + hop[^1].X) / 2, hop[0].Y, Whose(layout, hop[0].Over),
                [.. hop.Select(c => Whose(layout, c.Under)).Distinct()]));
            hop.Clear();
        }
    }

    // Below zero is a sibling link: -1 is the first.
    private static string Whose(FamilyTreeLayout layout, int line)
    {
        if (line < 0)
        {
            var link = layout.SiblingLinks[-line - 1];
            return Names([.. layout.Nodes.Where(n => At(n, link.AX, link.AY) || At(n, link.BX, link.BY)).Select(n => n.Person)]) + " (siblings)";
        }
        var f = layout.Connectors[line];
        if (layout.Nodes.FirstOrDefault(n => FamilyLight.HangsFrom(f, n)) is { } child)
        {
            var parents = layout.Nodes.Where(n => child.Person.ParentIds?.Contains(n.Person.Id) == true).ToList();
            return Names([.. parents.OrderBy(n => n.X).Select(n => n.Person)]) + (f.Drops.Count == 1 ? " and their child" : " and their children");
        }
        return Names([.. layout.Nodes.Where(n => f.Couple is { } c && layout.Nodes.Any(m => m != n && FamilyLight.Joins(c, n, m)))
            .OrderBy(n => n.X).Select(n => n.Person)]);

        static bool At(LayoutNode n, double x, double y) => Math.Abs(n.X - x) < 1.5 && Math.Abs(n.Y - y) < 1.5;
    }

    private static string Names(IReadOnlyList<PersonDto> people) => people switch
    {
        [] => "Another family",
        [var a, var b] when a.LastName == b.LastName => $"{a.FirstName} & {b.FirstName} {b.LastName}".Trim(),
        _ => string.Join(" & ", people.Select(p => $"{p.FirstName} {p.LastName}".Trim())),
    };

    /// <summary>How many times one family's solid line crosses another's.</summary>
    public static int Count(FamilyTreeLayout layout) => Find(layout).Count(c => c.Under >= 0);

    private static List<Crossing> Find(FamilyTreeLayout layout)
    {
        var uprights = layout.Connectors.SelectMany((f, k) => Pieces(f).Select(s => (Owner: k, Line: s)))
            .Concat(layout.SiblingLinks.SelectMany((l, k) => l.Segments.Select(s => (Owner: -k - 1, Line: s))))
            .Where(u => Math.Abs(u.Line.X1 - u.Line.X2) < 0.5 && Math.Abs(u.Line.Y1 - u.Line.Y2) > 0.5)
            .Select(u => (u.Owner, X: u.Line.X1, Top: Math.Min(u.Line.Y1, u.Line.Y2), Bottom: Math.Max(u.Line.Y1, u.Line.Y2)))
            .OrderBy(u => u.X).ToList();

        // A line that only ends on another, or starts from it, doesn't cross it.
        IEnumerable<Crossing> Over(int owner, bool couple, double x1, double x2, double y) => uprights
            .Where(u => u.Owner != owner && u.X > Math.Min(x1, x2) + 1 && u.X < Math.Max(x1, x2) - 1 && u.Top < y - 1 && u.Bottom > y + 1)
            .Select(u => new Crossing(owner, couple, u.Owner, u.X, y));

        return [.. layout.Connectors.SelectMany((f, k) =>
            (f.Span is { } s ? Over(k, false, s.LeftX, s.RightX, s.Y) : [])
            .Concat(f.Couple is { } c
                ? c.Segments.Where(p => Math.Abs(p.Y1 - p.Y2) < 0.5).SelectMany(p => Over(k, true, p.X1, p.X2, p.Y1))
                : []))];
    }

    /// <summary>Whether a family's line is long and well back in the family, by age, so a change of
    /// focus changes nothing.</summary>
    public static bool IsFaint(FamilyUnit family, FamilyTreeLayout layout) =>
        family.Span is { } s && s.RightX - s.LeftX > LongBar && layout.Nodes.Count > 0
        && family.Drops.Max(d => d.BotY) < layout.Nodes.Max(n => n.Y) - FarBack;

    private static IEnumerable<(double X1, double Y1, double X2, double Y2)> Pieces(FamilyUnit f)
    {
        if (f.Couple is { } c)
            foreach (var s in c.Segments) yield return s;
        if (f.Stem.TopY < f.Stem.BotY) yield return (f.Stem.X, f.Stem.TopY, f.Stem.X, f.Stem.BotY);
        foreach (var d in f.Drops) yield return (d.CenterX, f.Stem.BotY, d.CenterX, d.BotY);
    }
}
