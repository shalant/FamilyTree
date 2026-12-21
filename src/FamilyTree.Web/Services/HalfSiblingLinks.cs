using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>
/// A light dotted link between half-siblings who sit near each other (asked 2026-12-20: Ray,
/// and his half-brothers Morton and William, hung from two different couples and read as
/// unrelated families). Drawn by the canvas, not the layout engine, so it works under every
/// engine, moves nobody and adds nothing to the crossing counts the engines are scored on.
/// </summary>
public static class HalfSiblingLinks
{
    /// <summary>Centre to centre. Further apart than this a line would run across the tree.</summary>
    public const double MaxDistanceX = 400;
    private const double EdgeGap = 3;
    private const double Clearance = 4;

    public sealed record Link(Guid A, Guid B, double X1, double Y1, double X2, double Y2);

    public static List<Link> Compute(IReadOnlyList<LayoutNode> nodes)
    {
        var links = new List<Link>();
        var seen = new HashSet<(Guid, Guid)>();
        var byParent = nodes
            .Where(n => n.Person.ParentIds is { Count: > 0 })
            .SelectMany(n => n.Person.ParentIds!.Select(p => (Parent: p, Node: n)))
            .GroupBy(x => x.Parent, x => x.Node);

        foreach (var children in byParent)
        {
            // Neighbours in left-to-right order: a chain, not every pair, so three brothers get two
            // short links rather than three crossing each other.
            var row = children.DistinctBy(n => n.Person.Id).OrderBy(n => n.X).ThenBy(n => n.Person.Id).ToList();
            for (var i = 0; i + 1 < row.Count; i++)
            {
                var a = row[i]; var b = row[i + 1];
                // Full siblings share the same parents, and already hang from one connector.
                if (a.Person.ParentIds!.ToHashSet().SetEquals(b.Person.ParentIds!)) continue;
                if (b.X - a.X > MaxDistanceX) continue;
                var key = a.Person.Id.CompareTo(b.Person.Id) < 0 ? (a.Person.Id, b.Person.Id) : (b.Person.Id, a.Person.Id);
                if (!seen.Add(key)) continue;

                var link = Between(a, b);
                if (!Blocked(link, nodes, a, b)) links.Add(link);
            }
        }
        return links;
    }

    private static Link Between(LayoutNode a, LayoutNode b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
        double ux = dx / len, uy = dy / len;
        double ra = a.Size / 2.0 + EdgeGap, rb = b.Size / 2.0 + EdgeGap;
        return new Link(a.Person.Id, b.Person.Id, a.X + ux * ra, a.Y + uy * ra, b.X - ux * rb, b.Y - uy * rb);
    }

    // A person standing on the line would hide it, or look like part of the link.
    private static bool Blocked(Link l, IReadOnlyList<LayoutNode> nodes, LayoutNode a, LayoutNode b) =>
        nodes.Any(n => n != a && n != b && Distance(n.X, n.Y, l) < n.Size / 2.0 + Clearance);

    private static double Distance(double px, double py, Link l)
    {
        double vx = l.X2 - l.X1, vy = l.Y2 - l.Y1, len2 = vx * vx + vy * vy;
        var t = len2 == 0 ? 0 : Math.Clamp(((px - l.X1) * vx + (py - l.Y1) * vy) / len2, 0, 1);
        double cx = l.X1 + t * vx, cy = l.Y1 + t * vy;
        return Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
    }
}
