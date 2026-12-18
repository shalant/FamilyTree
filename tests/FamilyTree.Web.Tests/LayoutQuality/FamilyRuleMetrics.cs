using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;

namespace FamilyTree.Web.Tests.LayoutQuality;

// The "does this keep a family together" rules, as numbers (layout v3 work, 2026-12-17).
// LayoutQualityMetrics scores how loose or tangled a layout is; these score the things a
// person looking at the tree notices first, from the user's own comparison of the layouts:
//
//   1. Nobody from another branch sits between siblings (Ida between Sarah and Ellen).
//   2. Half-siblings are drawn close (Ray and William are half-brothers by Louis).
//   3. A sibling's spouse is not placed between siblings (Michael between Eliza and Jillian).
//
// A group is every child of one parent, so half-siblings count: Ray, William and Morton are
// one group under Louis, and Ray and Eliza's pair is the group under Mitchell and Christina.
// These count and measure; they are not pass/fail, because some trees can't satisfy all three
// at once (a middle sibling's spouse has nowhere to go). See the priority order in
// docs/architecture-decisions/004-layout-engine-direction.md.
public static class FamilyRuleMetrics
{
    // Slack above and below a group's own rows when deciding who is "beside" it. Siblings sit
    // on rows by birth year, so a stranger counts as between them only on those rows.
    private const double RowSlack = 60;

    public static FamilyRuleReport Compute(FamilyTreeLayout layout, IReadOnlyList<PersonDto> people)
    {
        var at = layout.Nodes.ToDictionary(n => n.Person.Id);
        string Name(Guid id) => at.TryGetValue(id, out var n) ? n.Person.FirstName : id.ToString()[..8];

        // Children by parent. A person with two parents is in both parents' groups.
        var groups = people
            .SelectMany(p => (p.ParentIds ?? []).Select(parent => (parent, child: p.Id)))
            .GroupBy(x => x.parent)
            .Select(g => (Parent: g.Key, Children: g.Select(x => x.child).Where(at.ContainsKey).Distinct().ToList()))
            .Where(g => g.Children.Count >= 2)
            .ToList();

        var partnersOf = people.ToDictionary(p => p.Id, p => (p.SpouseIds ?? []).Concat(p.FormerSpouseIds ?? []).ToHashSet());

        var intruders = new List<string>();
        var spousesBetween = new List<string>();
        var seen = new HashSet<string>();
        foreach (var (parent, children) in groups)
        {
            var members = children.ToHashSet();
            var xs = children.Select(c => at[c].X).ToList();
            var ys = children.Select(c => at[c].Y).ToList();
            double left = xs.Min(), right = xs.Max(), top = ys.Min() - RowSlack, bottom = ys.Max() + RowSlack;
            var partners = children.SelectMany(c => partnersOf.GetValueOrDefault(c) ?? []).ToHashSet();
            var label = $"{string.Join(", ", children.OrderBy(c => at[c].X).Select(Name))}";

            foreach (var n in layout.Nodes)
            {
                if (members.Contains(n.Person.Id) || n.X <= left || n.X >= right || n.Y < top || n.Y > bottom) continue;
                var key = $"{string.Join(",", children.Order())}|{n.Person.Id}";
                if (!seen.Add(key)) continue;   // a full-sibling pair is also each parent's group; count once
                if (partners.Contains(n.Person.Id)) spousesBetween.Add($"{n.Person.FirstName} between {label}");
                else intruders.Add($"{n.Person.FirstName} between {label}");
            }
        }

        // Half-siblings: share at least one parent but not all of them. Full siblings are the
        // sibling-group rule above, not this one.
        var halfPairs = new List<HalfSiblingGap>();
        var byId = people.ToDictionary(p => p.Id);
        foreach (var a in people.Where(p => at.ContainsKey(p.Id)))
            foreach (var b in people.Where(p => at.ContainsKey(p.Id) && p.Id.CompareTo(a.Id) > 0))
            {
                var shared = (a.ParentIds ?? []).Intersect(b.ParentIds ?? []).Count();
                if (shared == 0 || ((a.ParentIds?.Count ?? 0) == (b.ParentIds?.Count ?? 0) && shared == a.ParentIds.Count)) continue;
                halfPairs.Add(new HalfSiblingGap(a.FirstName, b.FirstName, Math.Abs(at[a.Id].X - at[b.Id].X)));
            }

        return new FamilyRuleReport(
            intruders.Order().ToList(),
            halfPairs.OrderByDescending(h => h.Distance).ThenBy(h => h.A).ThenBy(h => h.B).ToList(),
            spousesBetween.Order().ToList());
    }
}

public sealed record HalfSiblingGap(string A, string B, double Distance);

public sealed record FamilyRuleReport(
    IReadOnlyList<string> StrangersBetweenSiblings,
    IReadOnlyList<HalfSiblingGap> HalfSiblingGaps,
    IReadOnlyList<string> SpousesBetweenSiblings)
{
    public double WidestHalfSiblingGap => HalfSiblingGaps.Count == 0 ? 0 : HalfSiblingGaps[0].Distance;
}
