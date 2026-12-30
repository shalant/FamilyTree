using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>
/// Who and which lines light up when someone on the tree is tapped (2026-12-28): their parents,
/// partners, children, brothers and sisters, and the lines that join them.
/// </summary>
public sealed record FamilyLight(IReadOnlySet<Guid> People, IReadOnlySet<int> Connectors)
{
    /// <summary>Null when that person isn't on the tree.</summary>
    public static FamilyLight? For(FamilyTreeLayout layout, Guid personId)
    {
        var nodes = layout.Nodes.ToDictionary(n => n.Person.Id);
        if (!nodes.TryGetValue(personId, out var me)) return null;
        var p = me.Person;

        List<LayoutNode> On(IEnumerable<Guid>? ids) => [.. (ids ?? []).Where(nodes.ContainsKey).Select(i => nodes[i])];
        var partners = On((p.SpouseIds ?? []).Concat(p.FormerSpouseIds ?? []));
        var children = On(p.ChildIds);
        var parents = On(p.ParentIds);
        // Everyone hanging from the same line, which half-siblings don't.
        var siblings = On(p.SiblingIds).Concat(parents.Count == 0 ? [] : layout.Nodes.Where(n =>
            (n.Person.ParentIds ?? []).ToHashSet().SetEquals(p.ParentIds ?? [])));

        var lines = layout.Connectors.Select((f, k) => (f, k))
            .Where(t => HangsFrom(t.f, me) || children.Any(c => HangsFrom(t.f, c))
                     || t.f.Couple is { } c && partners.Any(q => Joins(c, me, q)))
            .Select(t => t.k).ToHashSet();
        return new(partners.Concat(children).Concat(parents).Concat(siblings).Select(n => n.Person.Id).Append(personId).ToHashSet(), lines);
    }

    /// <summary>A sibling link lights up when it joins two people who are lit.</summary>
    public bool Lights(SiblingLink link, FamilyTreeLayout layout)
    {
        bool Lit(double x, double y) => layout.Nodes.Any(n => People.Contains(n.Person.Id) && Math.Abs(n.X - x) < 1.5 && Math.Abs(n.Y - y) < 1.5);
        return Lit(link.AX, link.AY) && Lit(link.BX, link.BY);
    }

    // Connectors carry no ids, only where they start and end.
    internal static bool HangsFrom(FamilyUnit f, LayoutNode n) => f.Drops.Any(d =>
        Math.Abs(d.CenterX - n.X) < 1.5 && Math.Abs(d.BotY - (n.Y - n.Size / 2.0)) < 8);

    internal static bool Joins(CoupleArc c, LayoutNode a, LayoutNode b) =>
        Ends(c.PartnerAX, c.PartnerBX, a.X, b.X) && Math.Abs(c.PeakY - Math.Max(a.Y, b.Y)) <= Math.Max(a.Size, b.Size);

    private static bool Ends(double a, double b, double x, double y) =>
        Math.Abs(a - x) < 1.5 && Math.Abs(b - y) < 1.5 || Math.Abs(a - y) < 1.5 && Math.Abs(b - x) < 1.5;
}
