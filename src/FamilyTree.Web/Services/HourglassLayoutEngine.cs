using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>
/// Who is on screen before anything is opened (prototype, 2026-12-30): the viewer's ancestors,
/// descendants, partners, brothers and sisters with their families, aunts and uncles with their
/// partners, and first cousins. Everyone else waits behind the nearest person shown.
/// </summary>
public static class CloseFamily
{
    /// <param name="opened">People whose "+N" was opened, in that order: each adds one step around them
    /// (parents, partners, children, brothers and sisters), so a far branch is reached a bit at a time.</param>
    public static HashSet<Guid> Of(List<PersonDto> people, Guid viewer, IEnumerable<Guid>? opened = null)
    {
        var byId = people.ToDictionary(p => p.Id);
        var shown = new HashSet<Guid>();
        if (!byId.TryGetValue(viewer, out var me)) return shown;

        List<Guid> Known(IEnumerable<Guid>? ids) => [.. (ids ?? []).Where(byId.ContainsKey)];
        List<Guid> Partners(Guid id) => [.. Known(byId[id].SpouseIds).Concat(Known(byId[id].FormerSpouseIds))
            .Concat(Known(byId[id].ChildIds).SelectMany(c => Known(byId[c].ParentIds))).Where(p => p != id).Distinct()];
        List<Guid> BrothersAndSisters(Guid id) => [.. Known(byId[id].ParentIds).SelectMany(p => Known(byId[p].ChildIds))
            .Concat(Known(byId[id].SiblingIds)).Where(s => s != id).Distinct()];

        void Household(Guid head) // them, their partners and all their descendants
        {
            var next = new Stack<Guid>([head]);
            var done = new HashSet<Guid>();
            while (next.TryPop(out var id))
            {
                if (!done.Add(id)) continue;
                shown.Add(id);
                shown.UnionWith(Partners(id));
                foreach (var c in Known(byId[id].ChildIds)) next.Push(c);
            }
        }

        Household(viewer);
        foreach (var s in BrothersAndSisters(viewer)) Household(s);
        foreach (var parent in Known(me.ParentIds))
        {
            shown.UnionWith(Partners(parent));
            foreach (var aunt in BrothersAndSisters(parent))
            {
                shown.Add(aunt);
                shown.UnionWith(Partners(aunt));
                shown.UnionWith(Known(byId[aunt].ChildIds));
            }
        }
        var up = new Stack<Guid>(Known(me.ParentIds));
        var climbed = new HashSet<Guid>();
        while (up.TryPop(out var id))
            if (climbed.Add(id)) { shown.Add(id); foreach (var p in Known(byId[id].ParentIds)) up.Push(p); }

        foreach (var id in (opened ?? []).Where(shown.Contains))
        {
            shown.UnionWith(Known(byId[id].ParentIds));
            shown.UnionWith(Partners(id));
            foreach (var other in Known(byId[id].ChildIds).Concat(BrothersAndSisters(id)))
            {
                shown.Add(other);
                shown.UnionWith(Known(byId[other].ParentIds)); // a half-brother hangs from both his parents
            }
        }
        return shown;
    }

    /// <summary>
    /// What is open after pressing <paramref name="person"/>'s "+N": only the steps that led to them, and what
    /// was opened round their brothers and sisters or those of anyone on the way. Everything else folds away,
    /// so wrong guesses don't pile up into a tangle (2027-01-01).
    /// </summary>
    public static List<Guid> Open(List<PersonDto> people, Guid viewer, IReadOnlyList<Guid> opened, Guid person)
    {
        var byId = people.ToDictionary(p => p.Id);
        var broughtBy = new Dictionary<Guid, Guid>(); // who was opened to bring each person into view
        var shown = Of(people, viewer);
        for (var k = 0; k < opened.Count; k++)
        {
            var now = Of(people, viewer, opened.Take(k + 1));
            foreach (var id in now.Where(id => !shown.Contains(id))) broughtBy[id] = opened[k];
            shown = now;
        }

        var way = new HashSet<Guid> { person };
        for (var at = person; broughtBy.TryGetValue(at, out var by) && way.Add(by);) at = by;
        bool Siblings(Guid a, Guid b) => byId.TryGetValue(a, out var p) && byId.TryGetValue(b, out var q)
            && ((p.SiblingIds ?? []).Contains(b) || (q.SiblingIds ?? []).Contains(a) || (p.ParentIds ?? []).Intersect(q.ParentIds ?? []).Any());
        return Reachable(people, viewer, [.. opened.Where(o => o != person && (way.Contains(o) || way.Any(w => Siblings(w, o)))), person]);
    }

    /// <summary>What is open after folding <paramref name="person"/>'s family away: nothing that was reached through it.</summary>
    public static List<Guid> Close(List<PersonDto> people, Guid viewer, IReadOnlyList<Guid> opened, Guid person) =>
        Reachable(people, viewer, opened.Where(o => o != person));

    private static List<Guid> Reachable(List<PersonDto> people, Guid viewer, IEnumerable<Guid> opened)
    {
        var kept = new List<Guid>();
        foreach (var id in opened)
            if (Of(people, viewer, kept).Contains(id)) kept.Add(id);
        return kept;
    }

    private static IEnumerable<Guid> Around(PersonDto p) =>
        new[] { p.ParentIds, p.ChildIds, p.SpouseIds, p.FormerSpouseIds, p.SiblingIds }.SelectMany(l => l ?? []);

    /// <summary>How many hidden people are reached through each person shown, everyone counted once.</summary>
    public static Dictionary<Guid, int> Behind(List<PersonDto> people, IReadOnlySet<Guid> shown)
    {
        var byId = people.ToDictionary(p => p.Id);
        var door = shown.Where(byId.ContainsKey).ToDictionary(id => id, id => id);
        var next = new Queue<Guid>(people.Select(p => p.Id).Where(door.ContainsKey));
        while (next.TryDequeue(out var id))
        {
            foreach (var other in Around(byId[id]))
                if (byId.ContainsKey(other) && door.TryAdd(other, door[id])) next.Enqueue(other);
        }
        return door.Where(d => !shown.Contains(d.Key)).GroupBy(d => d.Value).ToDictionary(g => g.Key, g => g.Count());
    }
}

/// <summary>
/// Prototype (2026-12-30): draws <see cref="CloseFamily"/> as an hourglass, ancestors fanning up
/// and descendants down. Nothing is searched. One left-to-right order is read straight off the
/// family (father's side, the viewer's generation, mother's side, each person's brothers and
/// sisters on the outside), which has no crossings for a family without remarriages or marriages
/// between relatives; then everyone is moved as close to under their parents as that order allows.
/// </summary>
public sealed class HourglassLayoutEngine(bool rows = false) : IFamilyTreeLayoutEngine
{
    private const double Partner = 200, NodeHalf = 50, LineHalf = 4, Gap = 20, Label = 38, RowHeight = 170;
    private const int Rounds = 4000;

    /// <summary>What to draw, and how many people wait behind each person in it.</summary>
    public sealed record Drawing(FamilyTreeLayout Layout, IReadOnlyDictionary<Guid, int> Behind);

    public FamilyTreeLayout ComputeLayout(List<PersonDto> people, List<CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId = null) =>
        Draw(people, couples, focusPersonId, anchorPersonId, [], []).Layout;

    /// <param name="opened">People whose "+N" was pressed, first one first.</param>
    /// <param name="line">The line from the viewer to someone ("Show me on the tree"). It is added with both parents
    /// of everyone on it and nobody else, in place of whatever was opened.</param>
    public Drawing Draw(List<PersonDto> people, List<CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId,
        IReadOnlyList<Guid> opened, IReadOnlyList<Guid> line)
    {
        if (people.Count == 0) return new(FamilyTreeLayout.Empty, new Dictionary<Guid, int>());
        people = [.. people.OrderBy(p => p.LastName, StringComparer.Ordinal).ThenBy(p => p.FirstName, StringComparer.Ordinal).ThenBy(p => p.Id)];
        var viewer = new[] { anchorPersonId, focusPersonId }.FirstOrDefault(id => people.Any(p => p.Id == id)) ?? people[0].Id;

        // Dated with everyone, so opening a branch doesn't change where an undated person stands.
        var dates = TimelineLayoutEngine.Dates(people, couples);
        if (line.Count > 0) opened = line; // the side it runs up goes outside, where there is room
        var shownIds = CloseFamily.Of(people, viewer, line.Count > 0 ? [] : opened);
        foreach (var person in people.Where(p => line.Contains(p.Id)))
            shownIds.UnionWith((person.ParentIds ?? []).Where(dates.ContainsKey).Append(person.Id));
        var (shown, shownCouples) = BranchFolds.Without(people, couples, people.Select(p => p.Id).Where(id => !shownIds.Contains(id)).ToHashSet());

        var firstYear = shown.Min(p => dates[p.Id].Year) / 10 * 10;
        var top = shown.Min(p => dates[p.Id].Layer);
        var y = shown.ToDictionary(p => p.Id, p => rows
            ? 60 + (int)((dates[p.Id].Layer - top) * RowHeight)
            : TimelineLayoutEngine.HeightOf(dates[p.Id].Year, firstYear));
        var size = shown.ToDictionary(p => p.Id, p => p.Id == viewer ? 80 : 70); // not by focus: a tap moves nobody

        var order = new Order(shown, viewer, opened).Run();
        var x = Place(order, shownCouples, shown.ToDictionary(p => p.Id), y, size, Line(shown, viewer));
        return new(TimelineLayoutEngine.DrawAt(shown, shownCouples, x, y, size, dates.ToDictionary(d => d.Key, d => d.Value.Layer - top),
            focusPersonId is { } f && shownIds.Contains(f) ? f : viewer, rows ? null : firstYear), CloseFamily.Behind(people, shownIds));
    }

    private static HashSet<Guid> Line(List<PersonDto> people, Guid viewer)
    {
        var byId = people.ToDictionary(p => p.Id);
        var line = new HashSet<Guid>();
        var up = new Stack<Guid>([viewer]);
        while (up.TryPop(out var id))
            if (byId.TryGetValue(id, out var p) && line.Add(id)) foreach (var parent in p.ParentIds ?? []) up.Push(parent);
        return line;
    }

    // Reads the order off the family. Lists run from the outside in; the mother's side is turned round.
    private sealed class Order(List<PersonDto> people, Guid viewer, IReadOnlyList<Guid> opened)
    {
        private readonly Dictionary<Guid, PersonDto> _byId = people.ToDictionary(p => p.Id);
        private readonly Dictionary<Guid, int> _place = people.Select((p, i) => (p.Id, i)).ToDictionary(t => t.Id, t => t.i);
        private readonly HashSet<Guid> _line = Line(people, viewer);
        private readonly HashSet<Guid> _done = [];

        public List<Guid> Run()
        {
            var (first, second) = Pair(Known(_byId[viewer].ParentIds), keepOrder: true);
            List<Guid> left = first is { } f ? Side(f) : [];
            List<Guid> right = second is { } s ? Side(s) : [];
            right.Reverse();
            var middle = ByAge(Siblings(viewer).Append(viewer)).SelectMany(Below).ToList();
            List<Guid> all = [.. left, .. middle, .. right];
            foreach (var p in people) all.AddRange(Below(p.Id)); // anyone reached some other way
            return all;
        }

        private List<Guid> Known(IEnumerable<Guid>? ids) => [.. (ids ?? []).Where(_byId.ContainsKey).Distinct().OrderBy(id => _place[id])];
        private IEnumerable<Guid> ByAge(IEnumerable<Guid> ids) => ids.OrderBy(id => _byId[id].BirthDate ?? DateOnly.MaxValue).ThenBy(id => _place[id]);

        private List<Guid> Siblings(Guid id)
        {
            var parents = Known(_byId[id].ParentIds);
            // Full brothers and sisters; a half-sibling is placed with their other parent, and a wife's sister
            // who married the same man (or anyone in the direct line) is placed as the partner, not the sister.
            return [.. Known(parents.SelectMany(p => _byId[p].ChildIds ?? []).Concat(_byId[id].SiblingIds ?? []))
                .Where(s => s != id && (Known(_byId[s].ParentIds) is var theirs) && (theirs.Count == 0 || theirs.All(parents.Contains))
                    && !Partners(s).Any(_line.Contains))];
        }

        private List<Guid> Partners(Guid id) => Known((_byId[id].SpouseIds ?? []).Concat(_byId[id].FormerSpouseIds ?? [])
            .Concat(Known(_byId[id].ChildIds).SelectMany(c => _byId[c].ParentIds ?? [])).Where(p => p != id));

        // Only one of two parents can have their relatives on the outside, where there is room. It is the one
        // whose side was opened first, so opening more later doesn't swap them; else the one with more people.
        private (Guid? Outer, Guid? Inner) Pair(List<Guid> parents, bool keepOrder)
        {
            if (parents.Count == 0) return (null, null);
            if (parents.Count == 1) return (parents[0], null);
            var (a, b) = (parents[0], parents[1]);
            var (first, second) = (Hanging(a), Hanging(b));
            var (openedA, openedB) = (FirstOpened(a, first), FirstOpened(b, second));
            var aOutside = openedA != openedB ? openedA < openedB
                : first.Count * 100 + Line(people, a).Count >= second.Count * 100 + Line(people, b).Count;
            return keepOrder || aOutside ? (a, b) : (b, a);
        }

        private int FirstOpened(Guid parent, HashSet<Guid> hanging)
        {
            var above = Line(people, parent);
            for (var k = 0; k < opened.Count; k++)
                if (above.Contains(opened[k]) || hanging.Contains(opened[k])) return k;
            return int.MaxValue;
        }

        // Everyone shown who belongs to this parent's side without being an ancestor.
        private HashSet<Guid> Hanging(Guid parent)
        {
            var hanging = new HashSet<Guid>();
            var next = new Stack<Guid>(Line(people, parent).SelectMany(a => Partners(a).Concat(Known(_byId[a].ChildIds)).Concat(Siblings(a))));
            while (next.TryPop(out var other))
                if (!_line.Contains(other) && hanging.Add(other))
                    foreach (var o in Partners(other).Concat(Known(_byId[other].ChildIds))) next.Push(o);
            // Brothers and sisters of the child the line comes from belong to both parents.
            hanging.ExceptWith(Known(_byId[parent].ChildIds).Where(_line.Contains).SelectMany(Siblings));
            return hanging;
        }

        // Someone in the viewer's direct line, with everybody above and outside them.
        private List<Guid> Side(Guid id)
        {
            if (!_done.Add(id)) return [];
            var (outer, inner) = Pair(Known(_byId[id].ParentIds), keepOrder: false);
            List<Guid> list = outer is { } o ? Side(o) : [];
            foreach (var s in ByAge(Siblings(id))) list.AddRange(Below(s, partnerFirst: true));
            // Each other marriage on the outside, its children under it, never past the one the line comes from.
            foreach (var other in Partners(id).Where(p => !_line.Contains(p) && !_done.Contains(p)))
            {
                foreach (var c in ByAge(Known(_byId[other].ChildIds).Where(c => !_line.Contains(c)))) list.AddRange(Below(c));
                if (_done.Add(other)) list.Add(other);
            }
            list.Add(id);
            if (inner is { } i) { var turned = Side(i); turned.Reverse(); list.AddRange(turned); }
            return list;
        }

        private List<Guid> Below(Guid id) => Below(id, false);

        private List<Guid> Below(Guid id, bool partnerFirst)
        {
            if (!_done.Add(id)) return [];
            var partners = Partners(id).Where(_done.Add).ToList();
            // One partner beside them; with two, one on each side, and each one's children on that side.
            var before = partners.Where((_, k) => k % 2 == (partnerFirst || partners.Count > 1 ? 0 : 1)).ToList();
            if (partners.Count > 1) before.Reverse();
            var after = partners.Except(before).ToList();
            List<Guid> household = [.. before, id, .. after];
            // Children in the order of the parents they hang from, so a child of one parent alone goes on that
            // parent's side and not across the couple's line (found 2026-12-30).
            var row = household.ToList();
            double Under(Guid child) => Known(_byId[child].ParentIds).Where(row.Contains).Average(p => (double)row.IndexOf(p));
            foreach (var c in ByAge(row.SelectMany(p => Known(_byId[p].ChildIds)).Distinct()).OrderBy(Under).ToList()) household.AddRange(Below(c));
            return household;
        }
    }

    private readonly record struct Box(int Block, double Offset, double Half, double Top, double Bottom);

    private static Dictionary<Guid, double> Place(List<Guid> order, List<CoupleDto> couples, Dictionary<Guid, PersonDto> byId,
        Dictionary<Guid, int> y, Dictionary<Guid, int> size, HashSet<Guid> line)
    {
        // Partners move as one, side by side in the order read off above.
        var root = order.ToDictionary(id => id);
        Guid Find(Guid id) { while (root[id] != id) id = root[id]; return id; }
        foreach (var c in couples) root[Find(c.PersonAId)] = Find(c.PersonBId);
        var blocks = order.GroupBy(Find).Select(b => b.ToList()).ToList();
        var blockOf = new Dictionary<Guid, int>();
        var offset = new Dictionary<Guid, double>();
        for (var b = 0; b < blocks.Count; b++)
            for (var k = 0; k < blocks[b].Count; k++) (blockOf[blocks[b][k]], offset[blocks[b][k]]) = (b, (k - (blocks[b].Count - 1) / 2.0) * Partner);

        var families = couples.Where(c => c.ChildIds.Count > 0).Select(c => (Parents: new[] { c.PersonAId, c.PersonBId }, Kids: c.ChildIds.Where(byId.ContainsKey).ToList())).ToList();
        var routed = families.SelectMany(f => f.Kids).ToHashSet();
        families.AddRange(order.Where(id => !routed.Contains(id)).SelectMany(id => (byId[id].ParentIds ?? []).Where(byId.ContainsKey).Select(p => (P: p, C: id)))
            .GroupBy(t => t.P).Select(g => (new[] { g.Key }, g.Select(t => t.C).ToList())));
        families.RemoveAll(f => f.Kids.Count == 0);

        // What takes up room: people with their names, and the lines straight down to and from them.
        var boxes = new List<(Box Box, int Place)>();
        var at = order.Select((id, k) => (id, k)).ToDictionary(t => t.id, t => t.k);
        foreach (var id in order) boxes.Add((new Box(blockOf[id], offset[id], NodeHalf, y[id] - size[id] / 2.0, y[id] + size[id] / 2.0 + Label), at[id]));
        foreach (var (parents, kids) in families)
        {
            var bar = kids.Min(k => y[k] - size[k] / 2.0) - 18;
            boxes.Add((new Box(blockOf[parents[0]], parents.Average(p => offset[p]), LineHalf, parents.Max(p => y[p] + size[p] / 2.0), bar), at[parents[0]]));
            foreach (var k in kids) boxes.Add((new Box(blockOf[k], offset[k], LineHalf, bar, y[k] - size[k] / 2.0), at[k]));
        }
        // How far apart two blocks must stand, whichever goes first, and how many of their pieces want which.
        var need = new Dictionary<(int L, int R), double>();
        var votes = new Dictionary<(int L, int R), int>();
        for (var i = 0; i < boxes.Count; i++)
            for (var j = 0; j < boxes.Count; j++)
            {
                var ((a, pa), (b, pb)) = (boxes[i], boxes[j]);
                if (a.Block == b.Block || Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top) < 1) continue;
                var pair = (a.Block, b.Block);
                need[pair] = Math.Max(need.GetValueOrDefault(pair, double.MinValue), a.Offset + a.Half + Gap + b.Half - b.Offset);
                votes[pair] = votes.GetValueOrDefault(pair) + (pa < pb ? 1 : 0);
            }
        // Where relatives married, "left of" can run in a circle (A, B, C, A), which nothing can satisfy and
        // which threw everyone into one pile. So a pair that would close a circle goes the other way round.
        var after = new HashSet<int>[blocks.Count];
        for (var b = 0; b < after.Length; b++) after[b] = [];
        bool Reaches(int from, int to)
        {
            var (seen, next) = (new HashSet<int>(), new Stack<int>([from]));
            while (next.TryPop(out var b))
            {
                if (b == to) return true;
                if (seen.Add(b)) foreach (var n in after[b]) next.Push(n);
            }
            return false;
        }
        var apart = new List<(int L, int R)>();
        foreach (var (l, r) in need.Keys.Where(k => k.L < k.R).OrderByDescending(k => Math.Abs(votes[k] - votes[(k.R, k.L)])).ThenBy(k => k.L).ThenBy(k => k.R))
        {
            var (first, second) = votes[(l, r)] >= votes[(r, l)] ? (l, r) : (r, l);
            if (Reaches(second, first)) (first, second) = (second, first);
            after[first].Add(second);
            apart.Add((first, second));
        }

        // Pull every family together, then push apart whoever is too close, many times over.
        var x = blocks.Select((b, k) => k * 10.0).ToArray();
        var limits = apart.Select(a => (a.L, a.R, Need: need[a])).OrderBy(a => a.L).ThenBy(a => a.R).ToArray();
        void Separate(int times)
        {
            for (var t = 0; t < times; t++)
            {
                var worst = 0.0;
                foreach (var (l, r, room) in limits)
                {
                    var short_ = room - (x[r] - x[l]);
                    if (short_ <= 0.01) continue;
                    x[l] -= short_ / 2; x[r] += short_ / 2;
                    worst = Math.Max(worst, short_);
                }
                if (worst < 0.05) break;
            }
        }
        double At(Guid id) => x[blockOf[id]] + offset[id];
        // Moves parents and children towards each other in balance (a projection), so it can only bring them
        // closer. Moving every child the full way instead sent 14 brothers and sisters off to infinity.
        void Pull(Guid[] parents, Guid leftmost, Guid rightmost, double part)
        {
            var share = new Dictionary<int, double> { [blockOf[parents[0]]] = -1 };
            foreach (var k in new[] { leftmost, rightmost }) share[blockOf[k]] = share.GetValueOrDefault(blockOf[k]) + 0.5;
            var weight = share.Values.Sum(s => s * s);
            if (weight < 0.01) return; // parent and child married into one row: they move together
            var off = (At(leftmost) + At(rightmost)) / 2 - parents.Average(At);
            foreach (var (b, s) in share) x[b] -= off * s / weight * part;
        }
        Separate(3000);
        for (var round = 0; round < Rounds; round++)
        {
            var pull = 0.3 * (1 - round / (double)Rounds) + 0.01;
            foreach (var (parents, kids) in families)
            {
                // Over the child the viewer comes from; over the middle of the children otherwise,
                // and for the viewer's own brothers and sisters.
                var own = kids.Where(k => line.Contains(k)).ToList();
                var ends = own.Count == 1 && (byId[own[0]].ChildIds ?? []).Any(line.Contains) ? own : kids;
                Pull(parents, ends.MinBy(At), ends.MaxBy(At), pull);
                foreach (var k in kids.Except(ends)) Pull(parents, k, k, pull * 0.1);
            }
            Separate(3);
        }
        Separate(20000);
        return order.ToDictionary(id => id, id => x[blockOf[id]] + offset[id]);
    }
}
