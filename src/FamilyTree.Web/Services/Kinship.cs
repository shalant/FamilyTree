using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;

namespace FamilyTree.Web.Services;

/// <summary>
/// "How am I related?" in words a reader can follow without knowing genealogy (2026-12-23): a chain of
/// possessives ("your mother's cousin", "your wife's brother"), never "once removed" or "in-law".
/// Blood comes first; failing that, one marriage at either end, then one at both. Anyone farther off
/// gets no answer rather than a guess.
/// </summary>
public static class Kinship
{
    /// <summary>The words, and the people stepped through from the viewer to the other person, in order.</summary>
    public sealed record Answer(string Words, IReadOnlyList<Guid> Path);

    public static string? Describe(IReadOnlyCollection<PersonDto> people, Guid meId, Guid otherId) =>
        Find(people, meId, otherId)?.Words;

    public static Answer? Find(IReadOnlyCollection<PersonDto> people, Guid meId, Guid otherId)
    {
        var byId = people.ToDictionary(p => p.Id);
        if (!byId.TryGetValue(meId, out var me) || !byId.TryGetValue(otherId, out var other)) return null;
        if (meId == otherId) return new("This is you", [meId]);

        // A partner is a partner first, even one who is also a cousin.
        foreach (var (spouse, former) in Spouses(me, byId))
            if (spouse.Id == otherId) return new($"Your {SpouseWord(spouse, former)}", [meId, otherId]);

        if (Blood(me, other, byId) is { } blood) return new($"Your {blood.Words}", blood.Path);

        var found = new List<(int Marriages, bool Former, int Steps, string Words, List<Guid> Path)>();
        foreach (var (s, former) in Spouses(me, byId))
            if (Blood(s, other, byId) is { } r)
                found.Add((1, former, r.Steps, $"{SpouseWord(s, former)}'s {r.Words}", [meId, .. r.Path]));
        foreach (var (t, former) in Spouses(other, byId))
            if (Blood(me, t, byId) is { } r)
                found.Add((1, former, r.Steps, $"{r.Words}'s {SpouseWord(other, former)}", [.. r.Path, otherId]));
        foreach (var (s, former1) in Spouses(me, byId))
            foreach (var (t, former2) in Spouses(other, byId))
                if (Blood(s, t, byId) is { } r)
                    found.Add((2, former1 || former2, r.Steps,
                        $"{SpouseWord(s, former1)}'s {r.Words}'s {SpouseWord(other, former2)}", [meId, .. r.Path, otherId]));

        if (found.Count == 0) return null;
        var best = found.OrderBy(f => f.Marriages).ThenBy(f => f.Former).ThenBy(f => f.Steps).First();
        return new($"Your {best.Words}", best.Path);
    }

    private static IEnumerable<(PersonDto Person, bool Former)> Spouses(PersonDto p, Dictionary<Guid, PersonDto> byId)
    {
        foreach (var id in p.SpouseIds ?? [])
            if (byId.TryGetValue(id, out var s)) yield return (s, false);
        foreach (var id in p.FormerSpouseIds ?? [])
            if (byId.TryGetValue(id, out var s)) yield return (s, true);
    }

    // A person (Other empty), or the unrecorded parents of two people linked as siblings who share
    // nobody on the tree, so the link counts like any other brother or sister.
    private readonly record struct Node(Guid Id, Guid Other = default);

    private static IEnumerable<Node> Up(Node node, Dictionary<Guid, PersonDto> byId)
    {
        if (node.Other != default || !byId.TryGetValue(node.Id, out var p)) yield break;
        foreach (var id in p.ParentIds ?? [])
            if (byId.ContainsKey(id)) yield return new Node(id);
        foreach (var id in p.SiblingIds ?? [])
            if (byId.TryGetValue(id, out var s) && !(s.ParentIds ?? []).Intersect(p.ParentIds ?? []).Any())
                yield return p.Id.CompareTo(id) < 0 ? new Node(p.Id, id) : new Node(id, p.Id);
    }

    // Every ancestor of a person, with how many generations up and by which child it was reached.
    private static Dictionary<Node, (int Depth, Node Child)> Ancestors(Guid id, Dictionary<Guid, PersonDto> byId)
    {
        var start = new Node(id);
        var seen = new Dictionary<Node, (int Depth, Node Child)> { [start] = (0, start) };
        var queue = new Queue<Node>([start]);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            foreach (var up in Up(node, byId))
                if (seen.TryAdd(up, (seen[node].Depth + 1, node))) queue.Enqueue(up);
        }
        return seen;
    }

    private static (string Words, int Steps, List<Guid> Path)? Blood(PersonDto from, PersonDto to, Dictionary<Guid, PersonDto> byId)
    {
        var mine = Ancestors(from.Id, byId);
        var theirs = Ancestors(to.Id, byId);
        var shared = mine.Keys.Where(theirs.ContainsKey)
            .OrderBy(k => mine[k].Depth + theirs[k].Depth)
            .ThenBy(k => k.Other != default)
            .ThenBy(k => k.Id)
            .ToList();
        if (shared.Count == 0) return null;

        var top = shared[0];
        var up = mine[top].Depth;
        var down = theirs[top].Depth;
        if (up == 0 && down == 0) return null;

        // The ancestor of `from` that many generations up, on the way to the shared one.
        PersonDto Ancestor(int generations)
        {
            var node = top;
            while (mine[node].Depth > generations) node = mine[node].Child;
            return byId[node.Id];
        }

        string words;
        if (down == 0) words = AncestorWord(up, to.Gender);
        else if (up == 0) words = DescendantWord(down, to.Gender);
        else if (up == 1 && down == 1) words = SiblingWord(from, to);
        else if (up == 1) words = to.Gender switch
        {
            Gender.Female => Greats(down - 2) + "niece",
            Gender.Male => Greats(down - 2) + "nephew",
            _ => "sibling's " + DescendantWord(down - 1, to.Gender),
        };
        else if (down == 1) words = to.Gender switch
        {
            Gender.Female => Greats(up - 2) + "aunt",
            Gender.Male => Greats(up - 2) + "uncle",
            _ => AncestorWord(up - 1, Ancestor(up - 1).Gender) + "'s sibling",
        };
        else if (up == down) words = CousinWord(up - 1);
        else if (up > down) words = $"{AncestorWord(up - down, Ancestor(up - down).Gender)}'s {CousinWord(down - 1)}";
        else words = $"{CousinWord(up - 1)}'s {DescendantWord(down - up, to.Gender)}";

        // Up from `from` to the shared ancestor, then down to `to`. The unrecorded parents of two
        // linked siblings are nobody, so the path steps straight from one to the other.
        var path = new List<Guid>();
        for (var node = top; ; node = mine[node].Child)
        {
            if (node.Other == default) path.Insert(0, node.Id);
            if (mine[node].Depth == 0) break;
        }
        for (var node = top; theirs[node].Depth > 0;)
        {
            node = theirs[node].Child;
            path.Add(node.Id);
        }

        return (words, up + down, path);
    }

    private static string Greats(int n) => string.Concat(Enumerable.Repeat("great-", Math.Max(0, n)));

    private static string AncestorWord(int generations, Gender? gender)
    {
        var parent = gender switch { Gender.Female => "mother", Gender.Male => "father", _ => "parent" };
        return generations == 1 ? parent : Greats(generations - 2) + "grand" + parent;
    }

    private static string DescendantWord(int generations, Gender? gender)
    {
        var child = gender switch { Gender.Female => "daughter", Gender.Male => "son", _ => "child" };
        if (generations == 1) return child;
        return Greats(generations - 2) + "grand" + child;
    }

    private static string SiblingWord(PersonDto from, PersonDto to)
    {
        var word = to.Gender switch { Gender.Female => "sister", Gender.Male => "brother", _ => "sibling" };
        var half = from.ParentIds is { Count: >= 2 } a && to.ParentIds is { Count: >= 2 } b
            && a.Intersect(b).Count() == 1;
        return half ? "half-" + word : word;
    }

    private static string CousinWord(int degree) => degree switch
    {
        1 => "cousin",
        2 => "second cousin",
        3 => "third cousin",
        _ => $"{degree}th cousin",
    };

    private static string SpouseWord(PersonDto p, bool former)
    {
        var word = p.Gender switch { Gender.Female => "wife", Gender.Male => "husband", _ => "partner" };
        return former ? "former " + word : word;
    }
}
