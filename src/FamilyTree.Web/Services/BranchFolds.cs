using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>
/// Small branches that can be folded away (2026-12-29). Where three large families meet, the search
/// can't remove the last crossing, but hiding a few people's descendants can. A branch is everyone
/// below one person, with the partners who married into it. It is never offered if it holds anyone
/// close to the viewer, or if someone in it is also tied to a family that stays on screen.
/// </summary>
public static class BranchFolds
{
    private const int MostPeople = 12;   // a bigger branch is too much to take off the tree
    private const int MostBranches = 14; // smallest first: each one, and each pair, is a search

    /// <summary>One branch under each person whose descendants may be folded away, keyed by them.</summary>
    public static Dictionary<Guid, HashSet<Guid>> All(List<PersonDto> people, Guid? viewer)
    {
        var byId = people.ToDictionary(p => p.Id);
        var branches = new Dictionary<Guid, HashSet<Guid>>();
        if (viewer is not { } me || !byId.ContainsKey(me)) return branches; // nobody to take the view of

        var near = Near(byId, me);
        // Whoever has parents on the tree first, so a couple's branch is filed under the child of the family.
        foreach (var head in people.OrderByDescending(p => Ids(p.ParentIds).Any(byId.ContainsKey)).ThenBy(p => p.Id))
        {
            var hidden = Below(byId, head.Id);
            if (hidden.Count == 0 || hidden.Count > MostPeople || hidden.Overlaps(near) || hidden.Contains(head.Id)) continue;

            var stays = Partners(head).Append(head.Id).ToHashSet();
            if (!hidden.All(id => Tied(byId, byId[id]).Where(byId.ContainsKey).All(o => hidden.Contains(o) || stays.Contains(o)))) continue;
            if (!branches.Values.Any(b => b.SetEquals(hidden))) branches[head.Id] = hidden;
        }
        return branches;
    }

    /// <summary>The tree without these people. Couples come from everyone, so a couple whose children
    /// are folded away keeps its line.</summary>
    public static (List<PersonDto> People, List<CoupleDto> Couples) Without(
        List<PersonDto> people, List<CoupleDto> couples, IReadOnlySet<Guid> hidden) =>
        hidden.Count == 0 ? (people, couples) :
        ([.. people.Where(p => !hidden.Contains(p.Id))],
         [.. couples.Where(c => !hidden.Contains(c.PersonAId) && !hidden.Contains(c.PersonBId))
             .Select(c => new CoupleDto
             {
                 PersonAId = c.PersonAId,
                 PersonBId = c.PersonBId,
                 IsFormer = c.IsFormer,
                 ChildIds = [.. c.ChildIds.Where(id => !hidden.Contains(id))],
             })]);

    /// <summary>
    /// The branches to fold: the one or two that leave the fewest crossings, preferring one branch to
    /// two and then the fewest people hidden. None if nothing crosses or folding doesn't help. Pairs matter: on the live
    /// tree neither of the two branches that help removes anything on its own.
    /// </summary>
    public static List<Guid> Choose(
        List<PersonDto> people, List<CoupleDto> couples, Guid? viewer,
        Func<List<PersonDto>, List<CoupleDto>, int> crossings)
    {
        var now = crossings(people, couples);
        if (now == 0) return [];

        var branches = All(people, viewer).OrderBy(b => b.Value.Count).ThenBy(b => b.Key).Take(MostBranches).ToList();
        var choices = branches.Select(b => new[] { b })
            .Concat(branches.SelectMany((a, i) => branches.Skip(i + 1).Select(b => new[] { a, b })))
            .Select(c => (Heads: c.Select(b => b.Key).ToList(), Hidden: c.SelectMany(b => b.Value).ToHashSet()))
            .OrderBy(c => c.Heads.Count).ThenBy(c => c.Hidden.Count); // one leaf that does it beats two

        List<Guid> best = [];
        foreach (var (heads, hidden) in choices)
        {
            var (shown, shownCouples) = Without(people, couples, hidden);
            var left = crossings(shown, shownCouples);
            if (left < now) (now, best) = (left, heads);
            if (now == 0) break;
        }
        return best;
    }

    // The viewer, their ancestors and descendants, parents, partners, brothers and sisters.
    private static HashSet<Guid> Near(Dictionary<Guid, PersonDto> byId, Guid me)
    {
        var self = byId[me];
        var near = Below(byId, me);
        near.Add(me);
        near.UnionWith(Partners(self));
        near.UnionWith(Ids(self.SiblingIds));
        foreach (var parent in Ids(self.ParentIds))
            if (byId.TryGetValue(parent, out var p)) near.UnionWith(Ids(p.ChildIds));

        var up = new Stack<Guid>(Ids(self.ParentIds));
        while (up.TryPop(out var id))
            if (near.Add(id) && byId.TryGetValue(id, out var p))
                foreach (var parent in Ids(p.ParentIds)) up.Push(parent);
        return near;
    }

    // Descendants, and whoever they married or had children with who has no parents on the tree.
    private static HashSet<Guid> Below(Dictionary<Guid, PersonDto> byId, Guid head)
    {
        var found = new HashSet<Guid>();
        var next = new Stack<Guid>(Ids(byId[head].ChildIds));
        while (next.TryPop(out var id))
        {
            if (!byId.TryGetValue(id, out var p) || !found.Add(id)) continue;
            foreach (var child in Ids(p.ChildIds)) next.Push(child);
            var others = Ids(p.ChildIds).SelectMany(c => byId.TryGetValue(c, out var child) ? Ids(child.ParentIds) : [])
                .Where(o => o != id);
            foreach (var partner in Partners(p).Concat(others))
                if (byId.TryGetValue(partner, out var other) && !Ids(other.ParentIds).Any(byId.ContainsKey)) next.Push(partner);
        }
        return found;
    }

    private static IEnumerable<Guid> Ids(List<Guid>? ids) => ids ?? [];
    private static IEnumerable<Guid> Partners(PersonDto p) => Ids(p.SpouseIds).Concat(Ids(p.FormerSpouseIds));
    // A sibling link between two who share a parent draws nothing, so it ties nobody to the screen
    // (half-siblings on the live tree, 2026-12-29).
    private static IEnumerable<Guid> Tied(Dictionary<Guid, PersonDto> byId, PersonDto p) =>
        Ids(p.ParentIds).Concat(Ids(p.ChildIds)).Concat(Partners(p))
            .Concat(Ids(p.SiblingIds).Where(s => !byId.TryGetValue(s, out var o) || !Ids(o.ParentIds).Intersect(Ids(p.ParentIds)).Any()));
}

/// <summary>
/// Works out in the background which branches are worth folding, so nobody waits: each try is a
/// whole layout search. The answer is kept for as long as the tree and the layout stay the same.
/// </summary>
public sealed class FoldAdvisor(IServiceScopeFactory scopes, ILogger<FoldAdvisor> logger)
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Task<IReadOnlyList<Guid>>> _answers = new();
    private static readonly SemaphoreSlim OneAtATime = new(1);

    /// <summary>The branches to start folded, or null while that is still being worked out.</summary>
    public IReadOnlyList<Guid>? Ready(IFamilyTreeLayoutEngine engine, List<PersonDto> people, List<CoupleDto> couples, Guid? viewer) =>
        Ask(engine, people, couples, viewer) is { IsCompletedSuccessfully: true } done ? done.Result : null;

    internal Task<IReadOnlyList<Guid>> Ask(IFamilyTreeLayoutEngine engine, List<PersonDto> people, List<CoupleDto> couples, Guid? viewer)
    {
        // Settled now: a selector forwards to whatever its viewer picks, and they may pick again.
        var target = engine is SelectedLayoutEngine selected ? selected.Target : engine;
        var copy = people.ToList();
        var copiedCouples = couples.ToList();
        var key = Key(target, copy, viewer);
        if (_answers.TryGetValue(key, out var known)) return known;

        var layoutName = target is KeptLayoutEngine kept ? kept.Id : target.GetType().Name;
        if (Saved(viewer, layoutName, key) is { } saved)
            return _answers.GetOrAdd(key, Task.FromResult(saved));

        return _answers.GetOrAdd(key, _ => Task.Run(async () =>
        {
            await OneAtATime.WaitAsync();
            try
            {
                IReadOnlyList<Guid> heads = BranchFolds.Choose(copy, copiedCouples, viewer, (shown, shownCouples) =>
                {
                    // The gate is taken per try, so a visitor waits for one search at most.
                    var layout = LayoutGate.Run(target, shown, shownCouples, null, viewer);
                    return layout.SoftCorners ? LineCrossings.Count(layout) : 0;
                });
                await SaveAsync(viewer, layoutName, key, heads);
                return heads;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not work out which branches to fold");
                return [];
            }
            finally { OneAtATime.Release(); }
        }));
    }

    // What someone opened in the close-family layout is theirs, not worked out: it outlives changes to the tree.
    private const string OpenedLayout = "Opened", OpenedKey = "always";

    /// <summary>The people this viewer opened in the close-family layout, first one first.</summary>
    public IReadOnlyList<Guid> Opened(Guid? viewer) => Saved(viewer, OpenedLayout, OpenedKey) ?? [];

    public Task RememberOpenedAsync(Guid? viewer, IReadOnlyList<Guid> opened) => SaveAsync(viewer, OpenedLayout, OpenedKey, opened);

    // Losing the saved copy only costs time, so neither of these may stop the tree drawing.
    private IReadOnlyList<Guid>? Saved(Guid? viewer, string layout, string key)
    {
        if (viewer is not { } person) return null;
        try
        {
            using var scope = scopes.CreateScope();
            return scope.ServiceProvider.GetService<ISavedFoldService>()?.Get(person, layout, key);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the saved folds");
            return null;
        }
    }

    private async Task SaveAsync(Guid? viewer, string layout, string key, IReadOnlyList<Guid> heads)
    {
        if (viewer is not { } person) return;
        try
        {
            using var scope = scopes.CreateScope();
            if (scope.ServiceProvider.GetService<ISavedFoldService>() is { } store)
                await store.SaveAsync(person, layout, key, heads);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not save the folds");
        }
    }

    private static string Key(IFamilyTreeLayoutEngine engine, List<PersonDto> people, Guid? viewer)
    {
        // The build is part of it, so new layout code chooses again.
        var sb = new System.Text.StringBuilder(typeof(FoldAdvisor).Module.ModuleVersionId.ToString())
            .Append(engine is KeptLayoutEngine kept ? kept.Id : engine.GetType().Name).Append(viewer);
        foreach (var p in people.OrderBy(p => p.Id))
        {
            sb.Append(p.Id).Append(p.FirstName).Append(p.LastName).Append(p.BirthDate);
            foreach (var list in new[] { p.ParentIds, p.SpouseIds, p.FormerSpouseIds, p.SiblingIds })
                sb.Append('|').AppendJoin(',', (list ?? []).Order());
        }
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
