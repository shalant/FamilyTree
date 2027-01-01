using System.Runtime.InteropServices;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;
using Line = (double X1, double Y1, double X2, double Y2);
// Who stands left of whom: the blocks of each layer, the people in each block, and how it scored.
using Order = (double Score, System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<int>> Rows, System.Collections.Generic.List<System.Collections.Generic.List<int>> Members);

namespace FamilyTree.Web.Services;

/// <summary>
/// PROTOTYPE replacement for <see cref="FamilyTreeLayoutEngine"/> (ADR 004, option 1, started
/// 2026-10-17). Keeps the exact birth-year timeline on the Y axis, but places people the way
/// layered graph drawing does instead of with per-case rules:
///
///   1. Generation layers, solved from two rules: partners share a layer, and a child sits at
///      least one layer below each parent. A family with no recorded parents floats down to
///      just above its children, so families don't need aligned generations. Layers decide
///      left-to-right order only; they are never drawn.
///   2. Everyone married to each other forms one rigid block, partners SpouseSpacingX apart,
///      so a couple from two different families (Ellen + Marc) can't be pulled apart.
///   3. Blocks are ordered within each layer by searching for the arrangement whose finished
///      drawing scores best (DrawingJudge, 2026-12-18): a DFS start and barycentre sweeps,
///      then turning couples and moving blocks one at a time. An orphan sibling (no parents on the tree)
///      shares their sibling's layer and stays beside them in every order tried. The anchor
///      (the signed-in user's own person) puts their first parent's side on the left, as the
///      archived engine does, by mirroring the finished order.
///   4. Y is the birth year. A dateless person's year comes from relatives, held between
///      their parents' and children's years with MinParentChildGap either side; dateless
///      partners share one year.
///   5. X positions are solved together: children are pulled under their parents and parents
///      over their children. Two blocks must keep NodeSpacingX apart only if they share a
///      layer or actually overlap in height, so a family can use empty space at a different
///      height.
///
/// Connectors are built by the archived engine's own connector builder, then adjusted here:
/// child bars get their own heights (BarRouter), couple lines reach both partners, and corners
/// are rounded (ConnectorPaths). TimelineEngineSuiteTests reruns the fuzz invariants and the
/// transition pairs against this engine (ADR 004 step 4). Known gaps are listed in
/// docs/architecture-decisions/004-layout-engine-direction.md.
/// </summary>
public class TimelineLayoutEngine : IFamilyTreeLayoutEngine
{
    // The last version cut from this code (docs/Testing/layout-versions.md). Anything changed
    // since is unreleased; the picker shows this engine as "Newest". Set by
    // scripts/cut-layout-version.ps1, never by hand.
    public const string Version = "v8";

    // The day that version was cut, shown beside it in the picker so a screenshot says which
    // code drew it. Set by the same script.
    public const string VersionDate = "28-dec-26";

    // Same values as FamilyTreeLayoutEngine, so the two can be compared like for like.
    private const int NodeSpacingX = 120;
    private const int SpouseSpacingX = 200;
    private const int PaddingX = 90;
    private const int PaddingY = 10;
    private const int ComponentGapX = 320;
    private const int FocusSize = 80;
    private const int Gen1Size = 70;
    private const int DefaultSize = 60;
    private const double PxPerYear = 6.5;
    // Lines are placed as if everyone were Gen1Size, but most circles are drawn at DefaultSize, so the line
    // down from a couple starts this much higher than where it was placed (2026-12-27).
    private const double DrawnSmaller = (Gen1Size - DefaultSize) / 2.0;

    private const int GenerationYears = 25;   // assumed parent-to-child gap when inferring a year
    private const int MinParentChildGap = 20; // an inferred year never puts a child closer than this
    private const int LabelHeight = 40;       // name + year drawn under a node
    private const int VerticalMargin = 10;    // extra clearance when deciding two blocks overlap in height

    private const int OrderingIterations = 6;
    private const int SearchTries = 1500;  // drawings scored per starting order, at most
    private const double MinGain = 5;      // a change must make the drawing at least this much better
    private const double ClearlyBetter = 50; // how much the second starting order must win by
    // Above this many people v5's search leaves a clearly worse drawing than need be (17,469 against
    // about 11,000 at 150 people); below it, it was within 4% of anything a far longer search found.
    private const int LargeTree = 80;
    private const int LargeRounds = 4;
    private const int LargeTries = 4000;     // drawings tried per round
    private const double Wander = 300;       // how much worse a step may be, at the start of a round
    // The search in the background, and for a large tree still tangled after all that (v6, 2026-12-27):
    // see Search in OrderLayers.
    private const int StillTangled = 3;      // more faults than this (crossings, lines through people or names)
    private const int QuickRounds = 12, QuickDraws = 12; // as below, while a visitor waits
    private const int SmallPart = 45;        // a part this small is arranged as it is, not cut further
    private const int DrawsPerPerson = 50;   // changes tried, per person in the part, each time over
    private const int Regroupings = 300;     // orders tried of the families round one couple
    private const int RegroupShare = 65;     // of 100 rounds, how many regroup, where a couple is crowded (was 30 until 2026-12-28)
    private const int BestOrders = 6;        // of those, how many are worth improving
    private const int PoolSize = 8;          // good drawings kept, to combine
    private const double PartWander = 2500;  // how much worse a step may be, at the start of arranging a part
    private const double PairWander = 1000;  // and after combining two drawings
    private const double Cooling = 0.02;     // what is left of that by the end
    private const double GlanceSlack = 1500; // how wrong a glance may be about a drawing's score
    internal const double MuchBetter = 0.95;  // otherwise v5's drawing stays, so people don't move for little
    private const int RelaxIterations = 60;
    private const int PolishIterations = 150;

    // How many arrangements this instance has had to search for; the rest it remembered.
    internal int Searches { get; private set; }

    /// <summary>Who stands left of whom in a drawing that was kept: a place across the tree for
    /// each person. Only the order counts, not the distances.</summary>
    public sealed record Kept(string Id, IReadOnlyDictionary<Guid, double> Places);

    /// <summary>What <see cref="FindBetter"/> found. Lower scores are better. Tangles are lines that
    /// cross, lie along each other or run through people or names.</summary>
    public sealed record Found(IReadOnlyDictionary<Guid, double> Places, double Score, double ShownScore, int Tangles, int ShownTangles)
    {
        /// <summary>The best few drawings met, best first, to go on from: pass them to the next search.</summary>
        public IReadOnlyList<IReadOnlyDictionary<Guid, double>> Pool { get; init; } = [Places];
    }

    // What a run should do besides an ordinary search.
    private sealed class Plan(IReadOnlyList<IReadOnlyDictionary<Guid, double>> shown, int rounds, int seed, Action? tick)
    {
        public readonly IReadOnlyList<IReadOnlyDictionary<Guid, double>> Shown = shown;
        public readonly int Rounds = rounds, Seed = seed; // no rounds: draw it as it is, without searching
        public readonly Action? Tick = tick;
        public double Score, ShownScore;
        public int Tangles, ShownTangles;
        // Only measuring: the arrangements people are looking at are neither read nor replaced.
        public bool Measuring { get; init; }
        public Func<int> CountTangles = () => 0; // in the drawing scored last
        public readonly Dictionary<Guid, double> Places = [];
        public readonly List<List<Dictionary<Guid, double>>> Pools = []; // for each separate family tree, best first
    }

    public FamilyTreeLayout ComputeLayout(
        List<PersonDto> people,
        List<CoupleDto> couples,
        Guid? focusPersonId,
        Guid? anchorPersonId = null) => Compute(people, couples, focusPersonId, anchorPersonId, null, "");

    /// <summary>Draws a kept arrangement (2026-12-27). People added since are fitted in beside their
    /// relatives and everyone else stays in order, so there is nothing to wait for.</summary>
    public FamilyTreeLayout ComputeKept(
        List<PersonDto> people, List<CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId, Kept kept) =>
        Compute(people, couples, focusPersonId, anchorPersonId, new Plan([kept.Places], 0, 0, null), $"/kept {kept.Id}");

    /// <summary>
    /// Searches for as many rounds as asked, starting from the best of the drawings people see now.
    /// Meant for the background (<see cref="LayoutImprover"/>): <paramref name="tick"/> runs before
    /// every drawing, so the caller can pause it, or stop it by throwing.
    /// </summary>
    public Found FindBetter(
        List<PersonDto> people, List<CoupleDto> couples, IReadOnlyList<IReadOnlyDictionary<Guid, double>> shown,
        int rounds, int seed, Action? tick = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rounds, 1);
        var plan = new Plan(shown, rounds, seed, tick);
        Compute(people, couples, null, null, plan, "");
        // The best of each separate family tree together, then the second best of each, and so on.
        var pool = Enumerable.Range(0, plan.Pools.Max(p => p.Count))
            .Select(k => plan.Pools.Where(p => p.Count > 0).SelectMany(p => p[Math.Min(k, p.Count - 1)]).ToDictionary()).ToList();
        return new Found(plan.Places, plan.Score, plan.ShownScore, plan.Tangles, plan.ShownTangles) { Pool = pool.Count > 0 ? pool : [plan.Places] };
    }

    // Somebody has to be far from their parents where three large families meet, and it should be the
    // oldest (asked for 2026-12-28): full cost for anyone up to 50 years above the youngest, less from
    // there, a fifth from 100 on. By age, not by who is in focus, so a click moves nobody.
    internal static double CostOfDistance(double yearsAboveYoungest) => 1 - 0.8 * Math.Clamp((yearsAboveYoungest - 50) / 50, 0, 1);

    /// <summary>How tangled a drawing is, and how far children stand from under their parents on average.</summary>
    internal (int Tangles, double FromParents) Faults(
        List<PersonDto> people, List<CoupleDto> couples, IReadOnlyDictionary<Guid, double> places)
    {
        var plan = new Plan([places], 0, 0, null) { Measuring = true };
        Compute(people, couples, null, null, plan, "");
        var away = people.Select(p => (p.Id, Parents: p.ParentIds.Where(plan.Places.ContainsKey).ToList())).Where(p => p.Parents.Count > 0)
            .Select(p => Math.Abs(plan.Places[p.Id] - p.Parents.Average(i => plan.Places[i])));
        return (plan.ShownTangles, away.DefaultIfEmpty(0).Average());
    }

    private FamilyTreeLayout Compute(
        List<PersonDto> people, List<CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId, Plan? plan, string keySuffix)
    {
        if (people.Count == 0)
            return FamilyTreeLayout.Empty;

        // Canonical order first, so nothing depends on how the caller sorted (the R5 lesson).
        people = [.. people.OrderBy(p => p.LastName, StringComparer.Ordinal)
                           .ThenBy(p => p.FirstName, StringComparer.Ordinal)
                           .ThenBy(p => p.Id)];
        var g = new Graph(people, couples);

        var layer = AssignLayers(g);
        var years = AssignYears(g, layer);

        var minYear = years.Min() / 10 * 10;
        var maxYear = (years.Max() + 9) / 10 * 10;
        var canvasHeight = (int)((maxYear - minYear + 1) * PxPerYear + PaddingY * 2);

        var components = g.Components();
        var componentOf = new int[g.N];
        for (var c = 0; c < components.Count; c++)
            foreach (var i in components[c]) componentOf[i] = c;

        var y = years.Select(yr => PaddingY + (int)((yr - minYear) * PxPerYear)).ToArray();

        // Depth reported to the canvas: the layer, counted from the top of each family tree.
        var depth = new int[g.N];
        foreach (var comp in components)
        {
            var top = comp.Min(i => layer[i]);
            foreach (var i in comp) depth[i] = layer[i] - top;
        }

        var focus = focusPersonId is { } fid && g.Index.TryGetValue(fid, out var fi) ? fi : -1;
        var size = new int[g.N];
        for (var i = 0; i < g.N; i++)
            size[i] = i == focus ? FocusSize
                : focus >= 0 && componentOf[i] == componentOf[focus] && Math.Abs(layer[i] - layer[focus]) <= 1 ? Gen1Size
                : DefaultSize;

        var side = LineageSides(g, anchorPersonId);
        var key = ArrangementKey(g, layer, years) + keySuffix;

        // Each family tree is solved on its own, then they sit side by side.
        var x = new double[g.N];
        var dividers = new List<ComponentDivider>();
        double cursor = PaddingX;
        double? previousEnd = null;
        foreach (var comp in components)
        {
            plan?.Pools.Add([]);
            var local = PlaceComponent(g, comp, layer, years, y, side, $"{key}/{componentOf[comp[0]]}", plan, out var searched);
            if (searched && plan is not { Measuring: true }) Searches++;
            var minX = comp.Min(i => local[i]);
            if (previousEnd is { } end)
                dividers.Add(new ComponentDivider((end + cursor) / 2, 0, canvasHeight));
            foreach (var i in comp) x[i] = local[i] - minX + cursor;
            if (plan is not null) foreach (var i in comp) plan.Places[g.People[i].Id] = x[i];
            previousEnd = comp.Max(i => x[i]);
            cursor = previousEnd.Value + ComponentGapX;
        }

        var nodeMap = new Dictionary<Guid, LayoutNode>();
        for (var i = 0; i < g.N; i++)
            nodeMap[g.People[i].Id] = new LayoutNode(g.People[i], (int)Math.Round(x[i]), y[i], depth[i], i == focus, size[i]);

        // Bars get their heights with everyone the same size, as in the drawing the search scored.
        // With the real sizes, which depend on who is focused, a bar's usual place moved 5 and that
        // could swap which of two bars went on top: on the live tree (2026-12-24) an arrangement
        // scored with 2 crossings was drawn with 9.
        var even = nodeMap.ToDictionary(kv => kv.Key, kv => kv.Value with { Size = Gen1Size });
        var evenLines = RouteChildBars(Connect(even), even.Values);
        var connectors = Connect(nodeMap).Select((f, u) => f.Span is { } span && evenLines[u].Span is { } bar
            ? f with { Stem = f.Stem with { BotY = bar.Y }, Span = span with { Y = bar.Y } } : f).ToList();
        var siblingLinks = RouteSiblingLinks(g, even, [.. evenLines.SelectMany(LinesOf)]);

        List<FamilyUnit> Connect(Dictionary<Guid, LayoutNode> nodes) =>
            AttachCoupleLines(BuildConnectors(people, g.Couples, nodes, clearLabels: true), g.Couples, nodes);

        var bandHeight = Math.Max((int)(PxPerYear * 10), 80);
        var bands = new List<GenerationBand>();
        for (var year = minYear; year <= maxYear; year += 10)
            bands.Add(new GenerationBand(year, PaddingY + (int)((year - minYear) * PxPerYear), bandHeight));

        return new FamilyTreeLayout(
            [.. nodeMap.Values],
            bands,
            connectors,
            siblingLinks,
            dividers,
            (int)Math.Ceiling(previousEnd ?? 0) + PaddingX,
            canvasHeight,
            focus >= 0 ? depth[focus] : 0) { SoftCorners = true };
    }

    /// <summary>The generation and the birth year, known or inferred, each person is drawn at.</summary>
    internal static Dictionary<Guid, (int Layer, int Year)> Dates(List<PersonDto> people, List<CoupleDto> couples)
    {
        var g = new Graph(people, couples);
        var layer = AssignLayers(g);
        var years = AssignYears(g, layer);
        return Enumerable.Range(0, g.N).ToDictionary(i => g.People[i].Id, i => (layer[i], years[i]));
    }

    internal static int HeightOf(int year, int firstYear) => PaddingY + (int)((year - firstYear) * PxPerYear);

    /// <summary>Draws the lines round people another engine has placed (HourglassLayoutEngine, 2026-12-30).
    /// No <paramref name="firstYear"/> means heights aren't years, so there are no decades to mark.</summary>
    internal static FamilyTreeLayout DrawAt(
        List<PersonDto> people, List<CoupleDto> couples, Dictionary<Guid, double> x, Dictionary<Guid, int> y,
        Dictionary<Guid, int> size, Dictionary<Guid, int> depth, Guid focus, int? firstYear)
    {
        var g = new Graph(people, couples);
        var left = people.Min(p => x[p.Id]) - PaddingX;
        var nodes = people.ToDictionary(p => p.Id, p => new LayoutNode(p, (int)Math.Round(x[p.Id] - left), y[p.Id], depth[p.Id], p.Id == focus, size[p.Id]));
        var lines = RouteChildBars(AttachCoupleLines(BuildConnectors(people, g.Couples, nodes, clearLabels: true), g.Couples, nodes), nodes.Values);
        var links = RouteSiblingLinks(g, nodes, [.. lines.SelectMany(LinesOf)]);
        var height = nodes.Values.Max(n => n.Y) + 100;
        var bands = new List<GenerationBand>();
        for (var year = firstYear ?? int.MaxValue; year < int.MaxValue && HeightOf(year, firstYear!.Value) < height; year += 10)
            bands.Add(new GenerationBand(year, HeightOf(year, firstYear.Value), Math.Max((int)(PxPerYear * 10), 80)));
        return new FamilyTreeLayout([.. nodes.Values], bands, lines, links, [], nodes.Values.Max(n => n.X) + PaddingX, height, depth[focus]) { SoftCorners = true };
    }

    // Partners far apart in age: the connector builder draws their line at the lower one's
    // height, so it stopped in mid-air under the higher one's name, joined to nobody. Start it
    // at the higher partner's circle and step down just past their name instead, unless that
    // tangles it with another family's lines (people with several marriages, in crowded rows).
    // The builder lists the couples first, in the order given.
    private static List<FamilyUnit> AttachCoupleLines(List<FamilyUnit> families, List<CoupleDto> couples, Dictionary<Guid, LayoutNode> nodes)
    {
        var lines = families.SelectMany((f, k) => LinesOf(f).Select(l => (Owner: k, Line: l))).ToList();
        int Tangles(int k, CoupleArc arc) => arc.Segments.Sum(s => lines.Count(l => l.Owner != k && (Along(s, l.Line) || Cross(s, l.Line))));
        var result = families.ToList();
        for (var k = 0; k < couples.Count; k++)
        {
            if (families[k].Couple is not { } arc) continue;
            var (a, b) = (nodes[couples[k].PersonAId], nodes[couples[k].PersonBId]);
            var (aBottom, bBottom) = (a.Y + a.Size / 2.0, b.Y + b.Size / 2.0);
            var attached = arc.PeakY - aBottom >= NameZone
                    ? arc with { PartnerAY = aBottom, StepX = a.X + Math.Sign(b.X - a.X) * NameStep }
                : arc.PeakY - bBottom >= NameZone
                    ? arc with { PartnerBY = bBottom, StepX = b.X + Math.Sign(a.X - b.X) * NameStep }
                : arc;
            if (attached != arc && Tangles(k, attached) <= Tangles(k, arc)) result[k] = families[k] with { Couple = attached };
        }
        return result;
    }

    private const double NameZone = 38; // as the connector builder's LabelClearance and NameStepX
    private const double NameStep = 50;

    // The bar a family's children hang from used to sit a fixed 18 above its highest child, so
    // two families in one row shared a height. Where they also overlapped in width one read as
    // the other's: on the live tree (2026-12-18) a husband's bar ran along his wife's family
    // bar, and he looked like her brother. Each bar now picks its own height (BarRouter).
    internal static List<FamilyUnit> RouteChildBars(List<FamilyUnit> families, ICollection<LayoutNode> nodes)
    {
        var router = new BarRouter(families.Count, nodes.Count);
        var i = 0;
        foreach (var n in nodes) router.SetNode(i++, n.X, n.Y, n.Size, NameWidth(n.Person));
        foreach (var f in families)
            router.AddUnit(f.Stem.X, f.Stem.TopY, f.Stem.BotY, [.. f.Drops.Select(d => d.CenterX)], [.. f.Drops.Select(d => d.BotY)]);
        router.Route();
        return [.. families.Select((f, u) => f.Span is { } span && router.BarY[u] != span.Y
            ? f with { Stem = f.Stem with { BotY = router.BarY[u] }, Span = span with { Y = router.BarY[u] } } : f)];
    }

    // Width of the name under a circle: PersonNode cuts it off at 88.
    private static double NameWidth(PersonDto p) => Math.Min(88, Math.Max(p.FirstName.Length * 6.2, p.BirthDate is null ? 0 : 24));

    // Chooses how high each family's bar sits, in steps above its usual place: first clear of
    // other families' bars, people and names, then the fewest crossings, then as low as
    // possible. Which of two overlapping bars goes on top matters: the upper one's drops cross
    // the lower bar, the lower one's stem crosses the upper. Widest first, then a second look
    // at each once all are placed.
    private sealed class BarRouter(int units, int nodes)
    {
        private const double Step = 12, Clearance = 10;
        private const int Levels = 7;

        private readonly double[] _stemX = new double[units], _top = new double[units], _base = new double[units],
            _left = new double[units], _right = new double[units];
        private readonly double[][] _dropX = new double[units][], _dropY = new double[units][];
        private readonly double[] _nx = new double[nodes], _ny = new double[nodes], _nr = new double[nodes], _nw = new double[nodes];
        private int _n;
        public readonly double[] BarY = new double[units];

        public void Reset() => _n = 0;
        public void SetNode(int i, double x, double y, double size, double nameWidth) =>
            (_nx[i], _ny[i], _nr[i], _nw[i]) = (x, y, size / 2, nameWidth / 2);

        public void AddUnit(double stemX, double top, double bar, double[] dropX, double[] dropY)
        {
            var u = _n++;
            (_stemX[u], _top[u], _base[u], BarY[u], _dropX[u], _dropY[u]) = (stemX, top, bar, bar, dropX, dropY);
            var (l, r) = (stemX, stemX);
            foreach (var x in dropX) { l = Math.Min(l, x); r = Math.Max(r, x); }
            (_left[u], _right[u]) = (l, r);
        }

        private bool HasBar(int u) => _dropX[u].Length > 0 && _right[u] - _left[u] > 1;

        private double Pair(int i, double yi, int j, double yj)
        {
            if (_right[i] < _left[j] - 1 || _right[j] < _left[i] - 1) return 0;
            double cost = 0;
            var (bi, bj) = (HasBar(i), HasBar(j));
            if (bi && bj && Math.Abs(yi - yj) < Clearance && Math.Min(_right[i], _right[j]) - Math.Max(_left[i], _left[j]) > 2) cost += 4;
            if (bj) cost += Through(i, yi, j, yj);
            if (bi) cost += Through(j, yj, i, yi);
            return cost;
        }

        // How many of i's upright lines pass through j's bar.
        private int Through(int i, double yi, int j, double yj)
        {
            var count = 0;
            bool Inside(double x) => x > _left[j] + 0.5 && x < _right[j] - 0.5;
            if (Inside(_stemX[i]) && _top[i] < yj && yi > yj) count++;
            for (var d = 0; d < _dropX[i].Length; d++)
                if (Inside(_dropX[i][d]) && yi < yj && _dropY[i][d] > yj) count++;
            return count;
        }

        private double Alone(int u, double y, List<int> near)
        {
            double cost = 0;
            foreach (var n in near)
            {
                var dy = y - _ny[n];
                if (Math.Abs(dy) < _nr[n] + 4 && _nx[n] > _left[u] - _nr[n] && _nx[n] < _right[u] + _nr[n]) cost += 3;
                else if (dy > _nr[n] + 3 && dy < _nr[n] + 34 && _nx[n] + _nw[n] > _left[u] && _nx[n] - _nw[n] < _right[u]) cost += 2;
            }
            return cost;
        }

        // The people and other families that a bar could touch at any of its heights.
        private readonly List<int>[] _people = [.. Enumerable.Range(0, units).Select(_ => new List<int>())],
            _others = [.. Enumerable.Range(0, units).Select(_ => new List<int>())];

        private readonly int[]?[] _peopleLevel = new int[units][], _othersLevel = new int[units][];
        private double Highest(int u) => Math.Min(_top[u], _base[u] - (Levels - 1) * Step);
        private double Lowest(int u)
        {
            var lowest = _base[u];
            foreach (var y in _dropY[u]) lowest = Math.Max(lowest, y);
            return lowest;
        }

        private void FindNear(int u)
        {
            _people[u].Clear();
            _others[u].Clear();
            var (high, low) = (_base[u] - (Levels - 1) * Step, _base[u]);
            // Heights never change while a router is in use, so who is level with whom is worked out once.
            _peopleLevel[u] ??= [.. Enumerable.Range(0, _nx.Length).Where(n => _ny[n] + _nr[n] + 34 > high && _ny[n] - _nr[n] - 4 < low)];
            _othersLevel[u] ??= [.. Enumerable.Range(0, _n).Where(v => v != u && Highest(v) < Lowest(u) + Clearance && Highest(u) < Lowest(v) + Clearance)];
            foreach (var n in _peopleLevel[u]!)
                if (_nx[n] + _nr[n] + _nw[n] > _left[u] && _nx[n] - _nr[n] - _nw[n] < _right[u]) _people[u].Add(n);
            foreach (var v in _othersLevel[u]!)
                if (_right[u] >= _left[v] - 1 && _right[v] >= _left[u] - 1) _others[u].Add(v);
        }

        public void Route(int rounds = 3)
        {
            if (_n < 2) return;
            var order = new int[_n];
            for (var u = 0; u < _n; u++) order[u] = u;
            Array.Sort(order, (a, b) =>
            {
                var c = (_right[b] - _left[b]).CompareTo(_right[a] - _left[a]);
                return c != 0 ? c : a.CompareTo(b);
            });
            foreach (var u in order) if (HasBar(u)) FindNear(u);
            for (var round = 0; round < rounds; round++)
            {
                var moved = false;
                foreach (var u in order)
                {
                    if (!HasBar(u)) continue;
                    var (best, bestCost) = (BarY[u], double.MaxValue);
                    for (var level = 0; level < Levels; level++)
                    {
                        var y = _base[u] - level * Step;
                        if (level > 0 && y < _top[u] + Step) break;
                        var cost = level * 0.05 + Alone(u, y, _people[u]);
                        foreach (var v in _others[u])
                        {
                            if (cost >= bestCost) break;
                            cost += Pair(u, y, v, BarY[v]);
                        }
                        if (cost < bestCost - 1e-9) (best, bestCost) = (y, cost);
                        if (level == 0 && cost == 0) break;
                    }
                    if (best != BarY[u]) { BarY[u] = best; moved = true; }
                }
                if (!moved) break;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // JUDGING A DRAWING
    // ─────────────────────────────────────────────────────────────────────────

    // Scores the finished drawing of one family tree, so OrderLayers can choose between
    // arrangements by how they look instead of by a stand-in (2026-12-18). Until then it
    // counted crossings of imaginary straight parent-child lines, and v3's "keep siblings
    // together" pass then moved a couple in between a woman's parents and her without
    // noticing that it dragged her line through her husband's family. Mirrors the connector
    // builder's geometry and the tests' LayoutQualityMetrics/FamilyRuleMetrics; the weights say
    // how many units of line length each fault is worth.
    private sealed class DrawingJudge
    {
        // What each fault costs. `Usual` is v5's; trees of 80 and under are drawn with it, so they stay
        // as they are. `Closer` (2026-12-27) is for large trees and the background search: a crossing
        // costs as much as moving a child 2,500 further from under their parents, a line through
        // somebody or their name always costs more than a crossing, and only distance beyond the first
        // 150 counts, since a few brothers and sisters can't all stand right below their parents.
        // Strangers between siblings cost nothing there: charged one by one, a husband's brothers and their
        // children were too dear to put between his wife and her siblings, so the couple's own daughters
        // were drawn half a tree away from them instead.
        private sealed record Weights(double Merged, double ThroughPerson, double ThroughName, double Crossing, double Stranger, double ChildFar);
        private static readonly Weights Usual = new(450, 500, 200, 160, 220, 0), Closer = new(5000, 6000, 5000, 2500, 0, 1);
        private const double SpouseBetween = 60, PartnersApart = 200, HalfSiblingGap = 0.35, OffCentre = 0.25, Length = 0.1, Width = 0.15;
        private const double Near = 150, VeryFar = 600;
        private readonly Weights _w;
        private readonly bool _closer;

        private readonly record struct Unit(int A, int B, int[] Kids);
        private readonly record struct Seg(int Owner, double X1, double X2, double Y1, double Y2); // X1<=X2, Y1<=Y2

        private readonly int[] _comp, _y, _size;
        private readonly double[] _name, _labelHeight, _nearness;
        private readonly List<Unit> _units = [];
        private readonly List<(int[] Kids, (int Person, bool Partner)[] Level)> _groups = []; // and everyone else on the children's rows
        private readonly List<(int A, int B)> _half = [], _links = [];
        private readonly List<int[]> _linkSets = []; // siblings with no parent here in common, each set joined by links
        private readonly BarRouter _router;
        private readonly double[][] _dropX, _dropY;
        private readonly List<Seg> _flat = [], _upright = [];

        public DrawingJudge(Graph g, List<int> comp, int[] y, int[] size, bool closer)
        {
            (_closer, _w) = (closer, closer ? Closer : Usual);
            (_comp, _y, _size) = ([.. comp], y, size);
            _name = new double[g.N];
            _labelHeight = new double[g.N];
            _nearness = new double[g.N];
            var youngest = comp.Max(i => y[i]);
            foreach (var i in comp) _nearness[i] = CostOfDistance((youngest - y[i]) / PxPerYear);
            foreach (var i in comp) { _name[i] = NameWidth(g.People[i]); _labelHeight[i] = g.People[i].BirthDate is null ? 14 : 28; }

            // The same family units BuildConnectors draws.
            var inComp = comp.ToHashSet();
            var routed = new HashSet<int>();
            foreach (var c in g.Couples.Where(c => inComp.Contains(g.Index[c.PersonAId])))
            {
                int[] kids = [.. c.ChildIds.Where(g.Index.ContainsKey).Select(id => g.Index[id])];
                routed.UnionWith(kids);
                _units.Add(new Unit(g.Index[c.PersonAId], g.Index[c.PersonBId], kids));
            }
            foreach (var gr in comp.Where(i => !routed.Contains(i)).SelectMany(i => g.Parents[i].Select(p => (P: p, C: i))).GroupBy(t => t.P))
                _units.Add(new Unit(gr.Key, -1, [.. gr.Select(t => t.C)]));
            _dropX = [.. _units.Select(u => new double[u.Kids.Length])];
            _dropY = [.. _units.Select(u => new double[u.Kids.Length])];
            _router = new BarRouter(_units.Count, _comp.Length);

            foreach (var kids in comp.Select(p => g.Children[p]).Where(k => k.Count >= 2).DistinctBy(k => string.Join(",", k)))
            {
                var (t, b) = (kids.Min(k => y[k]) - 60, kids.Max(k => y[k]) + 60);
                _groups.Add(([.. kids], [.. comp.Where(n => y[n] >= t && y[n] <= b && !kids.Contains(n)).Select(n => (n, kids.Any(k => g.Partners[k].Contains(n))))]));
            }
            foreach (var a in comp)
            {
                foreach (var b in g.Parents[a].SelectMany(p => g.Children[p]).Where(b => b > a).Distinct())
                    if (!g.Parents[a].SequenceEqual(g.Parents[b])) _half.Add((a, b));
                foreach (var b in g.Siblings[a].Where(b => b > a && inComp.Contains(b) && !g.Parents[a].Intersect(g.Parents[b]).Any()))
                    _links.Add((a, b));
            }
            foreach (var (a, b) in _links)
            {
                var joined = _linkSets.Where(set => set.Contains(a) || set.Contains(b)).ToList();
                foreach (var set in joined) _linkSets.Remove(set);
                _linkSets.Add([.. joined.SelectMany(set => set).Append(a).Append(b).Distinct()]);
            }
        }

        private void Flat(int owner, double xa, double xb, double y)
        {
            if (Math.Abs(xa - xb) > 0.5) _flat.Add(new Seg(owner, Math.Min(xa, xb), Math.Max(xa, xb), y, y));
        }

        private void Upright(int owner, double x, double ya, double yb)
        {
            if (Math.Abs(ya - yb) > 0.5) _upright.Add(new Seg(owner, x, x, Math.Min(ya, yb), Math.Max(ya, yb)));
        }

        private (double X, double Top) Stem(Unit u, double[] x) => u.B >= 0
            ? ((x[u.A] + x[u.B]) / 2, Math.Max(_y[u.A], _y[u.B]) + Math.Max(_size[u.A], _size[u.B]) / 2.0)
            : (x[u.A], _y[u.A] + _size[u.A] / 2.0 + 38);

        private double CoupleEnd(int p, double lineY)
        {
            var bottom = _y[p] + _size[p] / 2.0;
            return lineY <= bottom + 5 ? lineY : bottom;
        }

        // Gives up as soon as the drawing is certain to score worse than `limit`, before the
        // slow part (routing the bars and comparing every line), and returns what it has so far.
        public double Cost(double[] x, double limit, int routing = 3)
        {
            _flat.Clear();
            _upright.Clear();
            Tangles = 0;
            _router.Reset();
            for (var i = 0; i < _comp.Length; i++) _router.SetNode(i, x[_comp[i]], _y[_comp[i]], _size[_comp[i]], _name[_comp[i]]);
            var families = PlaceFamilies(x);
            var siblings = Siblings(x);
            if (families + siblings + Length * _barLength > limit) return families + siblings + Length * _barLength;
            DrawFamilies(x, routing);
            var soFar = families + Links(x) + Lines();
            return soFar + siblings > limit ? soFar + siblings : soFar + People(x) + siblings;
        }

        private double _barLength;

        /// <summary>In the drawing scored last: crossings, merged lines and lines through people or names.</summary>
        public int Tangles { get; private set; }

        private double PlaceFamilies(double[] x)
        {
            double cost = 0;
            _barLength = 0;
            for (var u = 0; u < _units.Count; u++)
            {
                var (a, b, kids) = _units[u];
                var (stemX, top) = Stem(_units[u], x);
                if (b >= 0)
                {
                    var (ay, by) = (CoupleEnd(a, top), CoupleEnd(b, top));
                    if (Math.Abs(ay - by) < 0.5) Flat(u, x[a], x[b], ay);
                    else
                    {
                        var step = ay < top ? x[a] + Math.Sign(x[b] - x[a]) * 50 : x[b] + Math.Sign(x[a] - x[b]) * 50;
                        Flat(u, x[a], step, ay);
                        Upright(u, step, ay, by);
                        Flat(u, step, x[b], by);
                    }
                    var gap = Math.Abs(x[a] - x[b]) - SpouseSpacingX;
                    if (gap > 0.5) cost += PartnersApart + gap * 0.5;
                }

                var bar = kids.Length == 0 ? top : double.MaxValue;
                double kidSum = 0;
                for (var k = 0; k < kids.Length; k++)
                {
                    (_dropX[u][k], _dropY[u][k]) = (x[kids[k]], _y[kids[k]] - _size[kids[k]] / 2.0);
                    bar = Math.Min(bar, _dropY[u][k] - 18);
                    kidSum += x[kids[k]];
                    if (!_closer) continue;
                    var away = Math.Abs(x[kids[k]] - stemX);
                    cost += _w.ChildFar * _nearness[kids[k]] * (Math.Max(0, away - Near) + 0.5 * Math.Max(0, away - VeryFar));
                }
                if (kids.Length > 0)
                {
                    cost += OffCentre * Math.Abs(kidSum / kids.Length - stemX);
                    var (l, r) = (stemX, stemX);
                    foreach (var at in _dropX[u]) (l, r) = (Math.Min(l, at), Math.Max(r, at));
                    _barLength += r - l;
                }
                _router.AddUnit(stemX, Math.Min(top, bar), bar, _dropX[u], _dropY[u]);
            }
            return cost;
        }

        private void DrawFamilies(double[] x, int routing)
        {
            _router.Route(routing);
            for (var u = 0; u < _units.Count; u++)
            {
                if (_units[u].Kids.Length == 0) continue;
                var (stemX, top) = Stem(_units[u], x);
                var bar = _router.BarY[u];
                // An only child (nearly) right under their parents hangs from one line. As two that meet at
                // the bar, another family's bar at exactly that height crossed it without being counted.
                if (_closer && top < bar && _units[u].Kids.Length == 1 && Math.Abs(_dropX[u][0] - stemX) <= 12)
                {
                    Upright(u, stemX, top - DrawnSmaller, _dropY[u][0]);
                    continue;
                }
                // Circles are drawn up to 5 smaller than scored, so the line down starts that much higher. A bar
                // squeezed in between crossed it without being counted (2026-12-27).
                if (top < bar) Upright(u, stemX, top - (_closer ? DrawnSmaller : 0), bar);
                var (l, r) = (stemX, stemX);
                for (var k = 0; k < _dropX[u].Length; k++)
                {
                    l = Math.Min(l, _dropX[u][k]);
                    r = Math.Max(r, _dropX[u][k]);
                    Upright(u, _dropX[u][k], bar, _dropY[u][k]);
                }
                if (r - l > 1) Flat(u, l, r, bar);
            }
        }

        // As RouteSiblingLinks draws them: one bar over each set of siblings, the narrowest sets lowest, no
        // bar along another line. One per pair, as below, counted crossings that aren't drawn.
        private double LinkBars(double[] x)
        {
            double cost = 0;
            var owner = _units.Count;
            double Reach(int[] set) => set.Max(m => x[m]) - set.Min(m => x[m]);
            foreach (var set in _linkSets.OrderBy(Reach))
            {
                var (l, r) = (set.Min(m => x[m]), set.Max(m => x[m]));
                var top = set.Min(m => _y[m] - _size[m] / 2.0) - SiblingBarGap;
                var (bar, fewest) = (top, (Along: int.MaxValue / 2, Hits: 0, Crossings: 0));
                for (var k = 0; k < SiblingBarTries; k++)
                {
                    var y = top - k * SiblingBarStep;
                    var (along, hits, crossings) = (0, 0, 0);
                    foreach (var f in _flat)
                        if (Math.Abs(f.Y1 - y) < SiblingLineClearance && Math.Min(f.X2, r) - Math.Max(f.X1, l) > 2) along++;
                    foreach (var n in _comp)
                    {
                        if (x[n] + _name[n] / 2 < l || x[n] - _name[n] / 2 > r || set.Contains(n)) continue;
                        var below = y - _y[n];
                        if (below > -_size[n] / 2.0 && below < _size[n] / 2.0 + 4 + _labelHeight[n]) hits++;
                    }
                    foreach (var v in _upright)
                        if (v.X1 > l + 0.01 && v.X1 < r - 0.01 && v.Y1 < y - 0.01 && v.Y2 > y + 0.01) crossings++;
                    if ((along + hits, crossings).CompareTo((fewest.Along + fewest.Hits, fewest.Crossings)) < 0) (bar, fewest) = (y, (along, hits, crossings));
                    if (fewest == (0, 0, 0)) break;
                }
                Flat(owner, l, r, bar);
                foreach (var m in set) Upright(owner, x[m], bar, _y[m] - _size[m] / 2.0);
                cost += 0.3 * (r - l);
                owner++;
            }
            return cost;
        }

        private double Links(double[] x)
        {
            if (_closer) return LinkBars(x);
            double cost = 0;
            var owner = _units.Count;
            foreach (var (a, b) in _links)
            {
                var bar = Math.Min(_y[a] - _size[a] / 2.0, _y[b] - _size[b] / 2.0) - 30;
                Flat(owner, x[a], x[b], bar);
                Upright(owner, x[a], bar, _y[a] - _size[a] / 2.0);
                Upright(owner, x[b], bar, _y[b] - _size[b] / 2.0);
                cost += 0.3 * Math.Abs(x[a] - x[b]);
                owner++;
            }
            return cost;
        }

        private double Lines()
        {
            double cost = 0;
            var family = _units.Count; // sibling links have later owners; they get their own router
            // Sorted, so each line is compared only with those near it.
            _flat.Sort((a, b) => a.Y1.CompareTo(b.Y1));
            _upright.Sort((a, b) => a.X1.CompareTo(b.X1));
            var flat = CollectionsMarshal.AsSpan(_flat);
            var upright = CollectionsMarshal.AsSpan(_upright);
            for (var i = 0; i < flat.Length; i++)
            {
                ref var f = ref flat[i];
                cost += Length * (f.X2 - f.X1);
                for (var k = FirstFrom(upright, f.X1); k < upright.Length && upright[k].X1 < f.X2 - 0.01; k++)
                {
                    ref var v = ref upright[k];
                    if (v.Owner != f.Owner && v.X1 > f.X1 + 0.01 && v.Y1 < f.Y1 - 0.01 && v.Y2 > f.Y1 + 0.01) { cost += _w.Crossing; Tangles++; }
                }
                if (f.Owner >= family) continue;
                for (var j = i + 1; j < flat.Length && flat[j].Y1 - f.Y1 < 5; j++)
                {
                    ref var b = ref flat[j];
                    if (f.Owner != b.Owner && b.Owner < family && Math.Min(f.X2, b.X2) - Math.Max(f.X1, b.X1) > 2) { cost += _w.Merged; Tangles++; }
                }
            }
            for (var i = 0; i < upright.Length; i++)
            {
                ref var a = ref upright[i];
                cost += Length * (a.Y2 - a.Y1);
                if (a.Owner >= family) continue;
                for (var j = i + 1; j < upright.Length && upright[j].X1 - a.X1 < 5; j++)
                {
                    ref var b = ref upright[j];
                    if (a.Owner != b.Owner && b.Owner < family && Math.Min(a.Y2, b.Y2) - Math.Max(a.Y1, b.Y1) > 2) { cost += _w.Merged; Tangles++; }
                }
            }
            return cost;
        }

        private static int FirstBelow(ReadOnlySpan<Seg> sorted, double y)
        {
            var (lo, hi) = (0, sorted.Length);
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (sorted[mid].Y1 < y) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        private static int FirstFrom(ReadOnlySpan<Seg> sorted, double x)
        {
            var (lo, hi) = (0, sorted.Length);
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (sorted[mid].X1 < x) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        // Lines through people or their names, and the width they take up.
        private double People(double[] x)
        {
            double cost = 0, minX = double.MaxValue, maxX = double.MinValue;
            // Circles are drawn smaller than scored except around the focus, which puts names 5 higher.
            // Until 2026-12-27 a line in between counted as clear of the name and was drawn through it.
            foreach (var n in _comp)
            {
                var (px, py, r) = (x[n], _y[n], _size[n] / 2.0);
                (minX, maxX) = (Math.Min(minX, px), Math.Max(maxX, px));
                var (nl, nr, nt, nb) = (px - _name[n] / 2 + 1, px + _name[n] / 2 - 1, py + r + (_closer ? 1 : 6), py + r + 4 + _labelHeight[n]);
                var flat = CollectionsMarshal.AsSpan(_flat);
                for (var k = FirstBelow(flat, py - r); k < flat.Length; k++)
                {
                    ref var f = ref flat[k];
                    if (f.Y1 > nb) break; // sorted downwards
                    if (f.X2 < px - 45 || f.X1 > px + 45) continue;
                    if (Math.Abs(f.Y1 - py) < r - 2 && f.X1 < px - r - 5 && f.X2 > px + r + 5) { cost += _w.ThroughPerson; Tangles++; }
                    else if (f.Y1 > nt && f.Y1 < nb && f.X1 < nr && f.X2 > nl) { cost += _w.ThroughName; Tangles++; }
                    // Along the very bottom of somebody's circle, touching the circle and the name (2026-12-27).
                    else if (_closer && f.Y1 >= py + r - 2 && f.Y1 <= nt && f.X1 < px - r - 5 && f.X2 > px + r + 5) { cost += _w.ThroughName; Tangles++; }
                }
                var upright = CollectionsMarshal.AsSpan(_upright);
                for (var k = FirstFrom(upright, px - 45); k < upright.Length && upright[k].X1 < px + 45; k++)
                {
                    ref var v = ref upright[k];
                    if (Math.Abs(v.X1 - px) >= 45) continue;
                    if (Math.Abs(v.X1 - px) < r - 2 && v.Y1 < py - r - 5 && v.Y2 > py + r + 5) { cost += _w.ThroughPerson; Tangles++; }
                    else if (v.X1 > nl && v.X1 < nr && v.Y1 < nb && v.Y2 > nt) { cost += _w.ThroughName; Tangles++; }
                }
            }
            return cost + Width * (maxX - minX);
        }

        // Anyone else standing between one parent's children, and half-siblings far apart.
        private double Siblings(double[] x)
        {
            double cost = 0;
            foreach (var (kids, level) in _groups)
            {
                double l = double.MaxValue, r = double.MinValue;
                foreach (var k in kids) (l, r) = (Math.Min(l, x[k]), Math.Max(r, x[k]));
                foreach (var (n, partner) in level)
                    if (x[n] > l + 0.5 && x[n] < r - 0.5)
                        cost += partner ? SpouseBetween : _w.Stranger;
            }
            foreach (var (a, b) in _half)
                cost += HalfSiblingGap * Math.Max(0, Math.Abs(x[a] - x[b]) - NodeSpacingX) / Math.Sqrt(_half.Count);
            return cost;
        }
    }

    // Sibling links (siblings with no shared parent on the tree) treat people and the lines
    // already drawn as obstacles. Straight lines ran through whoever sat in between (Lillian
    // to her sister Libby through their husband Louis; Louis to David through Libby and
    // Tilly, on top of Louis to Tilly), and on the live tree four such lines around Louis
    // couldn't be told apart (2026-10-24). So the links of one set of siblings (Louis, Tilly,
    // David) share one route: all straight, or all brackets to one bar over them, the shape a
    // family's children hang from. Each set picks the route that lies along no other line
    // first (what sank the first bracket attempt on 2026-10-23: merged lines 646 to 827), then
    // the one through the fewest other people, then the fewest crossings, then the shortest,
    // so siblings with nothing between them keep a straight line. Narrowest sets first, so a
    // wider bar goes over the narrower ones.
    private const int SiblingBarGap = 18;  // the connector builder's span sits this far above a child
    private const int SiblingBarStep = 12; // further bars, each clear of the last (MergeDistance 3)
    private const int SiblingBarTries = 16;

    private static List<SiblingLink> RouteSiblingLinks(Graph g, Dictionary<Guid, LayoutNode> nodeMap, List<Line> drawn)
    {
        var pairs = Enumerable.Range(0, g.N)
            .SelectMany(i => g.Siblings[i].Where(s => s > i && !g.Parents[i].Intersect(g.Parents[s]).Any()).Select(s => (i, s)))
            .ToList();

        // Sets of siblings joined by these links.
        var root = Enumerable.Range(0, g.N).ToArray();
        int Find(int v) => root[v] == v ? v : root[v] = Find(root[v]);
        foreach (var (i, s) in pairs) root[Find(i)] = Find(s);
        LayoutNode Node(int i) => nodeMap[g.People[i].Id];
        var sets = pairs.GroupBy(p => Find(p.i))
            .Select(gr => gr.ToList())
            .OrderBy(set => set.SelectMany(p => new[] { Node(p.i).X, Node(p.s).X }).Max()
                          - set.SelectMany(p => new[] { Node(p.i).X, Node(p.s).X }).Min())
            .ToList();

        var links = new List<SiblingLink>();
        foreach (var set in sets)
        {
            var members = set.SelectMany(p => new[] { p.i, p.s }).Distinct().Select(Node).ToList();
            var memberIds = members.Select(m => m.Person.Id).ToHashSet();
            var others = nodeMap.Values.Where(n => !memberIds.Contains(n.Person.Id)).ToList();
            var top = members.Min(m => m.Y - m.Size / 2.0) - SiblingBarGap;
            // A sibling whose parents are here has a line of their own coming down to them, and the link
            // rises along it. That isn't another family's line; counting it as one (until 2026-12-27) made
            // a straight line through five people look better than a clear bar above them.
            bool Own(Line d) => Math.Abs(d.X1 - d.X2) < 0.5 && members.Any(m =>
            {
                if (Math.Abs(m.X - d.X1) >= 0.5) return false;
                // The piece touching the circle, or the one above it that this one hangs from.
                var (bottom, reach) = (Math.Max(d.Y1, d.Y2), m.Y - m.Size / 2.0);
                return Math.Abs(bottom - reach) < 1 || drawn.Any(e => Math.Abs(e.X1 - m.X) < 0.5 && Math.Abs(e.X2 - m.X) < 0.5
                    && Math.Abs(Math.Max(e.Y1, e.Y2) - reach) < 1 && Math.Abs(Math.Min(e.Y1, e.Y2) - bottom) < 1);
            });
            var strangers = drawn.Where(d => !Own(d)).ToList();
            var routes = new List<double?> { null }
                .Concat(Enumerable.Range(0, SiblingBarTries).Select(k => (double?)(top - k * SiblingBarStep)));
            // Drawn as a chain left to right (Louis to Tilly, Tilly to David), not the recorded
            // pairs (Louis to Tilly, Louis to David): one bar with one line to each sibling,
            // instead of two lines up from Louis on top of each other.
            var chain = members.OrderBy(m => m.X).ThenBy(m => m.Person.Id).ToList();
            var best = routes
                .Select(bar => chain.Zip(chain.Skip(1), (a, b) => new SiblingLink(a.X, a.Y, b.X, b.Y, bar)).ToList())
                .MinBy(route =>
                {
                    var segs = route.SelectMany(l => l.Segments).ToList();
                    var along = segs.Sum(s => strangers.Count(d => Along(s, d)));
                    var hits = segs.Sum(s => others.Count(n => DistanceToSegment(n.X, n.Y, s) < n.Size / 2.0 || ThroughName(n, s)));
                    var crossings = segs.Sum(s => drawn.Count(d => Cross(s, d)));
                    var length = segs.Sum(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1));
                    return (along + hits, crossings, length);
                })!;
            links.AddRange(best);
            drawn.AddRange(best.SelectMany(l => l.Segments));
        }

        // A line crossing a bar would read as hanging from it, so the bar gets a gap there
        // (after every set is routed, so later sets' lines count too). Only lines passing right
        // through: a sibling's own line ends at the bar, and a crossing within a gap of the
        // bar's end isn't given one.
        var upright = drawn.Where(d => Math.Abs(d.X1 - d.X2) < 0.5).ToList();
        return [.. links.Select(l =>
        {
            if (l.BarY is not { } bar) return l;
            var (left, right) = (Math.Min(l.AX, l.BX), Math.Max(l.AX, l.BX));
            var gaps = upright
                .Where(v => v.X1 > left + SiblingLink.JumpGap && v.X1 < right - SiblingLink.JumpGap
                         && Math.Min(v.Y1, v.Y2) < bar - 0.5 && Math.Max(v.Y1, v.Y2) > bar + 0.5)
                .Select(v => v.X1).Distinct().Order().ToList();
            return gaps.Count > 0 ? l with { Gaps = gaps } : l;
        })];
    }

    // A level or upright line through the name and year under somebody.
    private static bool ThroughName(LayoutNode n, Line s)
    {
        var (half, top) = (NameWidth(n.Person) / 2, n.Y + n.Size / 2.0 + 5);
        return Math.Max(s.X1, s.X2) > n.X - half && Math.Min(s.X1, s.X2) < n.X + half
            && Math.Max(s.Y1, s.Y2) > top && Math.Min(s.Y1, s.Y2) < top + (n.Person.BirthDate is null ? 14 : 28);
    }

    // Two level (or two upright) lines closer than SiblingLineClearance and sharing more than
    // 2 of their length. LayoutQualityMetrics counts lines within 3 as merged; a router held
    // to that put the sisters' bar 7 from Louis's siblings' bar on the live tree, which still
    // read as a double line (2026-10-24), so the router keeps further apart than the score.
    private const double SiblingLineClearance = 10;

    private static bool Along(Line a, Line b)
    {
        static bool Flat(Line s) => Math.Abs(s.Y1 - s.Y2) < 0.5;
        static bool Upright(Line s) => Math.Abs(s.X1 - s.X2) < 0.5;
        static double Shared(double a1, double a2, double b1, double b2) =>
            Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2));
        if (Flat(a) && Flat(b) && Math.Abs(a.Y1 - b.Y1) < SiblingLineClearance) return Shared(a.X1, a.X2, b.X1, b.X2) > 2;
        if (Upright(a) && Upright(b) && Math.Abs(a.X1 - b.X1) < SiblingLineClearance) return Shared(a.Y1, a.Y2, b.Y1, b.Y2) > 2;
        return false;
    }

    private static IEnumerable<Line> LinesOf(FamilyUnit f)
    {
        if (f.Couple is { } c)
            foreach (var piece in c.Segments) yield return piece;
        if (f.Stem.TopY < f.Stem.BotY) yield return (f.Stem.X, f.Stem.TopY, f.Stem.X, f.Stem.BotY);
        if (f.Span is { } s) yield return (s.LeftX, s.Y, s.RightX, s.Y);
        foreach (var d in f.Drops) yield return (d.CenterX, f.Stem.BotY, d.CenterX, d.BotY);
    }

    // Strict crossing: each line's ends lie on opposite sides of the other. Lines that only
    // touch or meet at an end (a sibling's link and their own couple line) don't count.
    private static bool Cross(Line a, Line b)
    {
        static double Side(Line l, double x, double y) => (l.X2 - l.X1) * (y - l.Y1) - (l.Y2 - l.Y1) * (x - l.X1);
        const double eps = 1e-6;
        static bool Apart(double p, double q) => (p > eps && q < -eps) || (p < -eps && q > eps);
        return Apart(Side(a, b.X1, b.Y1), Side(a, b.X2, b.Y2)) && Apart(Side(b, a.X1, a.Y1), Side(b, a.X2, a.Y2));
    }

    private static double DistanceToSegment(double px, double py, Line s)
    {
        var (dx, dy) = (s.X2 - s.X1, s.Y2 - s.Y1);
        var len = dx * dx + dy * dy;
        var t = len == 0 ? 0 : Math.Clamp(((px - s.X1) * dx + (py - s.Y1) * dy) / len, 0, 1);
        var (cx, cy) = (s.X1 + t * dx - px, s.Y1 + t * dy - py);
        return Math.Sqrt(cx * cx + cy * cy);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GRAPH
    // ─────────────────────────────────────────────────────────────────────────

    // People as indices 0..N-1 in canonical order, with every relation limited to people
    // actually in the list. Partner clusters: everyone joined by any chain of couples.
    private sealed class Graph
    {
        public readonly List<PersonDto> People;
        public readonly List<CoupleDto> Couples;
        public readonly Dictionary<Guid, int> Index = [];
        public readonly int N;
        public readonly List<int>[] Parents, Children, Partners, Siblings;
        public readonly int[] Cluster;

        public Graph(List<PersonDto> people, List<CoupleDto> couples)
        {
            People = people;
            N = people.Count;
            for (var i = 0; i < N; i++) Index[people[i].Id] = i;

            List<int> Ids(IEnumerable<Guid>? ids, int self) =>
                [.. (ids ?? []).Where(Index.ContainsKey).Select(id => Index[id]).Where(j => j != self).Distinct().Order()];

            Parents = new List<int>[N];
            Siblings = new List<int>[N];
            Children = new List<int>[N];
            Partners = new List<int>[N];
            for (var i = 0; i < N; i++)
            {
                Parents[i] = Ids(people[i].ParentIds, i);
                Siblings[i] = Ids(people[i].SiblingIds, i);
                Children[i] = [];
                Partners[i] = [];
            }
            for (var i = 0; i < N; i++)
                foreach (var p in Parents[i]) Children[p].Add(i);

            Couples = [.. couples
                .Where(c => c.PersonAId != c.PersonBId && Index.ContainsKey(c.PersonAId) && Index.ContainsKey(c.PersonBId))
                .OrderBy(c => Index[c.PersonAId]).ThenBy(c => Index[c.PersonBId])];
            foreach (var c in Couples)
            {
                var (a, b) = (Index[c.PersonAId], Index[c.PersonBId]);
                if (!Partners[a].Contains(b)) Partners[a].Add(b);
                if (!Partners[b].Contains(a)) Partners[b].Add(a);
            }
            foreach (var list in Partners) list.Sort();
            // Sibling links are symmetric in the mapper, but don't rely on it.
            for (var i = 0; i < N; i++)
                foreach (var s in Siblings[i].ToList())
                    if (!Siblings[s].Contains(i)) { Siblings[s].Add(i); Siblings[s].Sort(); }

            var root = Enumerable.Range(0, N).ToArray();
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            for (var i = 0; i < N; i++)
                foreach (var p in Partners[i])
                {
                    var (ra, rb) = (Find(i), Find(p));
                    if (ra != rb) root[Math.Max(ra, rb)] = Math.Min(ra, rb);
                }
            Cluster = [.. Enumerable.Range(0, N).Select(Find)];
        }

        // Everyone connected by any relation, each list in canonical order, ordered by first member.
        public List<List<int>> Components()
        {
            var seen = new bool[N];
            var result = new List<List<int>>();
            for (var s = 0; s < N; s++)
            {
                if (seen[s]) continue;
                var comp = new List<int>();
                var queue = new Queue<int>([s]);
                seen[s] = true;
                while (queue.Count > 0)
                {
                    var i = queue.Dequeue();
                    comp.Add(i);
                    foreach (var j in Parents[i].Concat(Children[i]).Concat(Partners[i]).Concat(Siblings[i]))
                        if (!seen[j]) { seen[j] = true; queue.Enqueue(j); }
                }
                comp.Sort();
                result.Add(comp);
            }
            return result;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // LAYERS
    // ─────────────────────────────────────────────────────────────────────────

    // Longest path from the top over partner clusters, then every cluster with children is
    // pulled down to just above its highest child (so parentless in-laws float to their
    // children's level instead of sitting at the top of the tree). Pulling down only ever
    // moves a cluster away from its own parents, so no rule breaks. A cycle (bad data, or
    // someone married to their own descendant) is broken by dropping the edges into one
    // cluster, chosen by canonical order so the result is deterministic.
    private static int[] AssignLayers(Graph g)
    {
        var clusters = g.Cluster.Distinct().Order().ToList();
        var ci = clusters.Select((c, k) => (c, k)).ToDictionary(t => t.c, t => t.k);
        var cl = g.Cluster.Select(c => ci[c]).ToArray();
        var c = clusters.Count;

        var outE = Enumerable.Range(0, c).Select(_ => new SortedSet<int>()).ToArray();
        var inE = Enumerable.Range(0, c).Select(_ => new SortedSet<int>()).ToArray();
        for (var i = 0; i < g.N; i++)
            foreach (var p in g.Parents[i])
                if (cl[p] != cl[i]) { outE[cl[p]].Add(cl[i]); inE[cl[i]].Add(cl[p]); }

        var indeg = inE.Select(s => s.Count).ToArray();
        var done = new bool[c];
        var dropped = new HashSet<(int, int)>();
        var ready = new SortedSet<int>(Enumerable.Range(0, c).Where(k => indeg[k] == 0));
        var order = new List<int>();
        while (order.Count < c)
        {
            if (ready.Count == 0)
            {
                var forced = Enumerable.Range(0, c).First(k => !done[k]);
                foreach (var u in inE[forced].Where(u => !done[u])) dropped.Add((u, forced));
                indeg[forced] = 0;
                ready.Add(forced);
            }
            var k0 = ready.Min;
            ready.Remove(k0);
            done[k0] = true;
            order.Add(k0);
            foreach (var o in outE[k0])
                if (!done[o] && !dropped.Contains((k0, o)) && --indeg[o] == 0) ready.Add(o);
        }

        bool Kept(int u, int v) => !dropped.Contains((u, v));
        var level = new int[c];
        foreach (var k in order)
            foreach (var o in outE[k].Where(o => Kept(k, o)))
                level[o] = Math.Max(level[o], level[k] + 1);
        // Childless clusters don't hold their parents up: Bud's son Elliot has no children,
        // and counting him would pin Bud to the top row although his other son Marc is three
        // generations down. Nor does a branch that hangs from this one family alone, with
        // nothing further down holding it: William, with only a childless daughter, held
        // Louis's family a layer higher than his half-brother Ray did, so adding her reordered
        // the whole live tree (2026-10-28). A branch with parents on another side too (Marc +
        // Ellen) does hold its parents: its layer comes from that side. Hanging clusters are
        // placed afterwards, top down, one layer below their parents. Reverse topological
        // order sees children first.
        var hanging = new bool[c];
        for (var idx = order.Count - 1; idx >= 0; idx--)
        {
            var k = order[idx];
            var kids = outE[k].Where(o => Kept(k, o)).ToList();
            hanging[k] = kids.All(o => hanging[o]) && (kids.Count == 0 || inE[k].Count(u => Kept(u, k)) == 1);
        }
        for (var idx = order.Count - 1; idx >= 0; idx--)
        {
            var k = order[idx];
            var kids = outE[k].Where(o => Kept(k, o) && !hanging[o]).ToList();
            if (kids.Count > 0) level[k] = Math.Max(level[k], kids.Min(o => level[o]) - 1);
        }
        void PlaceHanging()
        {
            foreach (var k in order.Where(k => hanging[k]))
            {
                var parents = inE[k].Where(u => Kept(u, k)).ToList();
                if (parents.Count > 0) level[k] = parents.Max(u => level[u]) + 1;
            }
        }

        // A family with no recorded parents but a Sibling link (an orphan sibling, like Bill
        // beside his brother Ray) takes their sibling's layer, as far as its own children
        // allow, so ordering can put the two side by side. Hanging children don't limit it
        // (they're placed below their parents afterwards), so an orphan sibling with a
        // childless daughter still joins their sibling's layer.
        var siblingClusters = Enumerable.Range(0, c).Select(_ => new SortedSet<int>()).ToArray();
        for (var i = 0; i < g.N; i++)
            foreach (var s in g.Siblings[i].Where(s => cl[s] != cl[i])) siblingClusters[cl[i]].Add(cl[s]);
        for (var round = 0; round < 2; round++)
        {
            PlaceHanging();
            foreach (var k in order.Where(k => siblingClusters[k].Count > 0 && !inE[k].Any(u => Kept(u, k))))
            {
                var target = siblingClusters[k].Max(s => level[s]);
                var kids = outE[k].Where(o => Kept(k, o) && !hanging[o]).ToList();
                if (kids.Count > 0) target = Math.Min(target, kids.Min(o => level[o]) - 1);
                level[k] = target;
            }
        }
        PlaceHanging();

        return [.. Enumerable.Range(0, g.N).Select(i => level[cl[i]])];
    }

    // ─────────────────────────────────────────────────────────────────────────
    // YEARS
    // ─────────────────────────────────────────────────────────────────────────

    // Recorded birth years are never changed. A dateless person takes the average of what
    // their dated (or already inferred) relatives suggest: a partner's year, a sibling's
    // year, a parent's year plus GenerationYears per layer, a child's minus. Repeated until
    // nothing new can be inferred. A family tree with no dates at all is placed by layer from
    // the dated trees' typical year for that layer (or from today). Last, an inferred year
    // is nudged so no child is closer than MinParentChildGap to a parent.
    private static int[] AssignYears(Graph g, int[] layer)
    {
        var known = g.People.Select(p => p.BirthDate is not null).ToArray();
        var year = g.People.Select(p => p.BirthDate is { } d ? (double?)d.Year : null).ToArray();

        bool progress;
        do
        {
            progress = false;
            var next = (double?[])year.Clone();
            for (var i = 0; i < g.N; i++)
            {
                if (year[i] is not null) continue;
                double sum = 0, weight = 0;
                void Add(double v, double w) { sum += v * w; weight += w; }
                foreach (var p in g.Partners[i]) if (year[p] is { } v) Add(v, 2);
                foreach (var p in g.Parents[i]) if (year[p] is { } v) Add(v + GenerationYears * Math.Max(1, layer[i] - layer[p]), 1);
                foreach (var ch in g.Children[i]) if (year[ch] is { } v) Add(v - GenerationYears * Math.Max(1, layer[ch] - layer[i]), 1);
                foreach (var s in g.Siblings[i].Concat(g.Parents[i].SelectMany(p => g.Children[p])).Where(s => s != i).Distinct())
                    if (year[s] is { } v) Add(v, 1);
                if (weight > 0) { next[i] = sum / weight; progress = true; }
            }
            year = next;
        } while (progress);

        if (year.Any(v => v is null))
        {
            var dated = Enumerable.Range(0, g.N).Where(i => known[i]).Select(i => year[i]!.Value - GenerationYears * layer[i]).Order().ToList();
            var offset = dated.Count > 0
                ? dated[dated.Count / 2]
                : DateTime.Today.Year - 20 - GenerationYears * layer.Max();
            // Even, so when a dateless tree shifts with the others' dates it moves a whole
            // number of pixels (2 years = 13px) and nobody in it moves a pixel more than the rest.
            offset = Math.Floor(offset / 2) * 2;
            for (var i = 0; i < g.N; i++) year[i] ??= offset + GenerationYears * layer[i];
        }

        // The dateless members of one partner cluster share a year (the invariant that dateless
        // couples share a row), and every dateless group is then held inside hard bounds: at
        // least MinParentChildGap after every parent and before every child, following chains
        // of dateless relatives to the nearest recorded year. Nudging one edge at a time
        // instead oscillated between a dateless person's parent and their dated child.
        // A cluster that is its own ancestor through its children (a parent and their own child
        // who are co-parents, or a partner who is also a grandchild of the other partner) can't
        // share a year: everyone must stay below their parents, so its dateless members are
        // bounded one by one instead.
        var clusterKids = new Dictionary<int, HashSet<int>>();
        for (var i = 0; i < g.N; i++)
            foreach (var p in g.Parents[i])
                (clusterKids.TryGetValue(g.Cluster[p], out var set) ? set : clusterKids[g.Cluster[p]] = []).Add(g.Cluster[i]);
        bool OnCycle(int k)
        {
            var seen = new HashSet<int>();
            var stack = new Stack<int>(clusterKids.GetValueOrDefault(k) ?? []);
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (x == k) return true;
                if (seen.Add(x)) foreach (var y in clusterKids.GetValueOrDefault(x) ?? []) stack.Push(y);
            }
            return false;
        }
        var cyclic = g.Cluster.Distinct().Where(OnCycle).ToHashSet();
        var unit = new int[g.N];
        for (var i = 0; i < g.N; i++)
            unit[i] = known[i] ? -1 : cyclic.Contains(g.Cluster[i]) ? g.N + i : g.Cluster[i];
        var units = Enumerable.Range(0, g.N).Where(i => !known[i]).GroupBy(i => unit[i])
            .ToDictionary(gr => gr.Key, gr => gr.ToList());
        var lo = units.Keys.ToDictionary(u => u, _ => double.NegativeInfinity);
        var hi = units.Keys.ToDictionary(u => u, _ => double.PositiveInfinity);
        double Lo(int i) => known[i] ? year[i]!.Value : lo[unit[i]];
        double Hi(int i) => known[i] ? year[i]!.Value : hi[unit[i]];
        for (var pass = 0; pass < g.N + 1; pass++)
        {
            var changed = false;
            foreach (var (u, members) in units)
            {
                var l = members.SelectMany(m => g.Parents[m]).Where(p => unit[p] != u)
                    .Select(p => Lo(p) + MinParentChildGap).DefaultIfEmpty(double.NegativeInfinity).Max();
                var h = members.SelectMany(m => g.Children[m]).Where(c => unit[c] != u)
                    .Select(c => Hi(c) - MinParentChildGap).DefaultIfEmpty(double.PositiveInfinity).Min();
                if (l > lo[u]) { lo[u] = l; changed = true; }
                if (h < hi[u]) { hi[u] = h; changed = true; }
            }
            if (!changed) break; // a parent cycle (bad data) never settles; the cap ends it
        }

        var result = year.Select(v => (int)Math.Round(v!.Value)).ToArray();
        foreach (var (u, members) in units)
        {
            var v = members.Average(m => year[m]!.Value);
            v = lo[u] <= hi[u] ? Math.Clamp(v, lo[u], hi[u])
                : double.IsFinite(hi[u]) ? hi[u] : lo[u]; // contradictory recorded dates: stay above the children
            foreach (var m in members) result[m] = (int)Math.Round(v);
        }

        // Dateless relatives with no recorded year anywhere along the chain have no bounds
        // above; this keeps them in generation order too (a parent and child who are also
        // co-parents share a layer, so their inferred years can tie).
        void Set(int i, int v) { foreach (var m in units[unit[i]]) result[m] = v; }
        for (var pass = 0; pass < 20; pass++)
        {
            var moved = false;
            for (var ch = 0; ch < g.N; ch++)
                foreach (var p in g.Parents[ch])
                {
                    if (result[ch] - result[p] >= MinParentChildGap || unit[ch] == unit[p] && unit[ch] >= 0) continue;
                    if (!known[ch] && result[p] + MinParentChildGap <= hi[unit[ch]]) { Set(ch, result[p] + MinParentChildGap); moved = true; }
                    else if (!known[p]) { Set(p, result[ch] - MinParentChildGap); moved = true; }
                }
            if (!moved) break;
        }
        return result;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ONE FAMILY TREE: blocks, order, then X
    // ─────────────────────────────────────────────────────────────────────────

    private sealed class Block(List<int> members, int layer)
    {
        public List<int> Members = members;
        public readonly int Layer = layer;
        public double Width => (Members.Count - 1) * SpouseSpacingX;
        public double Top, Bottom; // vertical extent incl. labels, Bottom also its line zone
        public double NodeBottom;  // vertical extent of the people alone
    }

    private sealed record Family(List<int> Parents, List<int> Children);

    private static double[] PlaceComponent(Graph g, List<int> comp, int[] layer, int[] years, int[] y, int[] side, string key, Plan? plan, out bool searched, Parts? parts = null)
    {
        var inComp = new HashSet<int>(comp);

        var blocks = comp.GroupBy(i => g.Cluster[i]).OrderBy(gr => gr.Min())
            .Select(gr => new Block(BlockOrder([.. gr], g), layer[gr.First()]))
            .ToList();
        var blockOf = new Dictionary<int, int>();
        for (var b = 0; b < blocks.Count; b++)
            foreach (var m in blocks[b].Members) blockOf[m] = b;

        var families = comp.Where(i => g.Parents[i].Count > 0)
            .GroupBy(i => string.Join(",", g.Parents[i]))
            .Select(gr => new Family(g.Parents[gr.First()], [.. gr]))
            .ToList();

        // Everyone counts as the same size, so where people stand never depends on who is focused
        // and the drawing the search scores is the one drawn. VerticalMargin has room for the
        // focused person's larger circle.
        var sizes = new int[g.N];
        Array.Fill(sizes, Gen1Size);
        foreach (var bl in blocks)
        {
            bl.Top = bl.Members.Min(m => y[m] - sizes[m] / 2.0) - VerticalMargin / 2.0;
            bl.Bottom = bl.NodeBottom = bl.Members.Max(m => y[m] + sizes[m] / 2.0 + LabelHeight) + VerticalMargin / 2.0;
        }
        // A family's line runs from its parents straight down to just above the highest child
        // (the connector builder's span sits 18 above the child's circle). The parents' block
        // counts as reaching down that far when deciding which blocks overlap in height, so
        // nobody from another family is packed into the path of that line.
        foreach (var f in families)
        {
            var spanY = f.Children.Min(c => y[c] - sizes[c] / 2.0) - 18;
            foreach (var b in f.Parents.Where(inComp.Contains).Select(p => blockOf[p]).Distinct())
                blocks[b].Bottom = Math.Max(blocks[b].Bottom, spanY);
        }
        var solver = new XSolver(g, blocks, blockOf, families);

        // The arrangement (who stands left of whom) is remembered: the canvas asks for the layout
        // on every render, and the search takes far longer than the rest.
        Dictionary<int, List<int>> rows;
        Arrangement? known = null;
        searched = plan is { Rounds: > 0 } or { Measuring: true } || !Arrangements.TryGetValue(key, out known);
        if (!searched)
        {
            rows = known!.Rows.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());
            for (var b = 0; b < blocks.Count; b++) blocks[b].Members = [.. known.Members[b]];
        }
        else
        {
            // Mostly new people: a kept order says too little, so search as if there were none.
            if (plan is { Rounds: 0 } && plan.Shown.All(places => comp.Count(m => !places.ContainsKey(g.People[m].Id)) * 4 > comp.Count)) plan = null;
            Dictionary<int, List<int>> Arrange(DrawingJudge judge, bool again) => OrderLayers(g, comp, blocks, blockOf, years, (r, limit, near) =>
            {
                // Most changes the search tries are far worse, and a glance is enough to tell.
                if (near is not null && judge.Cost(solver.Glance(r, near), limit + GlanceSlack, routing: 1) > limit + GlanceSlack)
                    return (double.MaxValue, near);
                var at = solver.Solve(r);
                return (judge.Cost(at, limit), at);
            }, plan, parts, again, (people, how) => SolvePart(g, people, layer, years, y, how));

            var closer = new DrawingJudge(g, comp, y, sizes, closer: true);
            if (plan is not null) plan.CountTangles = () => closer.Tangles;
            rows = Arrange(plan is null && parts is null ? new DrawingJudge(g, comp, y, sizes, closer: false) : closer, again: false);
            if (plan is null && parts is null && comp.Count > LargeTree)
            {
                int Tangles(Dictionary<int, List<int>> r) { closer.Cost(solver.Solve(r), double.MaxValue); return closer.Tangles; }
                var tangles = Tangles(rows);
                if (tangles > StillTangled)
                {
                    var members = blocks.Select(bl => bl.Members).ToList();
                    foreach (var bl in blocks) bl.Members = [.. bl.Members];
                    var others = Arrange(closer, again: true);
                    if (Tangles(others) < tangles) rows = others;
                    else for (var b = 0; b < blocks.Count; b++) blocks[b].Members = members[b];
                }
            }
            if (Arrangements.Count >= ArrangementsKept) Arrangements.Clear();
            // Not the parts of a family, which would push out the arrangements people are looking at.
            if (parts is null && plan is null or { Rounds: 0, Measuring: false }) Arrangements[key] = new Arrangement(rows.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()), [.. blocks.Select(bl => bl.Members.ToArray())]);
        }

        // The finished positions are mirrored, not the rows: solving the mirrored rows gave a
        // different drawing from the one that was scored.
        var x = solver.Solve(rows, straighten: true);
        return Mirrored(comp, rows, blocks, blockOf, side) ? [.. x.Select(v => -v)] : x;
    }

    // How to arrange one part of a family while searching (see Search in OrderLayers).
    private sealed record Parts(int Seed, Action? Tick, int Draws = DrawsPerPerson);

    // One part of the family on its own, at the heights and in the rows it has in the whole.
    private static Dictionary<Guid, double> SolvePart(Graph g, HashSet<int> set, int[] layer, int[] years, int[] y, Parts parts)
    {
        var who = Enumerable.Range(0, g.N).Where(set.Contains).ToList();
        var sub = new Graph([.. who.Select(i => g.People[i])], g.Couples);
        int[] Of(int[] all) => [.. who.Select(i => all[i])];
        var (l, yr, ys) = (Of(layer), Of(years), Of(y));
        var places = new Dictionary<Guid, double>();
        foreach (var comp in sub.Components())
        {
            var x = PlaceComponent(sub, comp, l, yr, ys, new int[sub.N], Guid.NewGuid().ToString(), null, out _, parts);
            foreach (var i in comp) places[sub.People[i].Id] = x[i];
        }
        return places;
    }

    private sealed record Arrangement(Dictionary<int, int[]> Rows, int[][] Members);

    // The anchor's first parent's side goes on the left, as in the archived engine (Doug's
    // mother's family left, his father's right). Worked out from the arrangement and not
    // stored with it, so everyone signed in shares one search.
    private static bool Mirrored(List<int> comp, Dictionary<int, List<int>> rows, List<Block> blocks, Dictionary<int, int> blockOf, int[] side)
    {
        double Pos(int m)
        {
            var bl = blocks[blockOf[m]];
            var row = rows[bl.Layer];
            return (row.IndexOf(blockOf[m]) + 0.5) / row.Count + (bl.Members.IndexOf(m) - (bl.Members.Count - 1) / 2.0) * 0.001;
        }
        return comp.Where(m => side[m] != 0).Sum(m => side[m] * (Pos(m) - 0.5)) < -1e-9;
    }

    // Shared by every viewer (the engine is created per circuit). Holds positions in a list, no
    // names; emptied when full, since recomputing is only slow, never wrong.
    private const int ArrangementsKept = 200;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Arrangement> Arrangements = new();

    // Everything the search reads, hashed: who is there (in canonical order), their layer, year
    // and name width, and every link. Not who is focused or signed in: neither changes it.
    private static string ArrangementKey(Graph g, int[] layer, int[] years)
    {
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < g.N; i++)
        {
            var p = g.People[i];
            sb.Append(p.Id.ToString("N")).Append(' ').Append(layer[i]).Append(' ').Append(years[i])
              .Append(' ').Append(p.FirstName.Length).Append(p.BirthDate is null ? 'u' : 'd');
            foreach (var list in new[] { g.Parents[i], g.Partners[i], g.Siblings[i] }) sb.Append('|').AppendJoin(',', list);
            sb.Append(';');
        }
        foreach (var c in g.Couples)
            sb.Append(g.Index[c.PersonAId]).Append('+').Append(g.Index[c.PersonBId]).Append(':')
              .AppendJoin(',', c.ChildIds.Where(g.Index.ContainsKey).Select(id => g.Index[id])).Append(';');
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
    }

    // Partners side by side. With more than two (second marriages), the person with the most
    // partners goes in the middle, their partners alternating right and left, anyone else
    // beside their own partner on the outside, so a chain of marriages lays out as a chain.
    // A person with three or more partners can't have them all beside them.
    private static List<int> BlockOrder(List<int> members, Graph g)
    {
        members.Sort();
        if (members.Count <= 2) return members;
        var set = new HashSet<int>(members);
        var hub = members.OrderByDescending(m => g.Partners[m].Count(set.Contains)).ThenBy(m => m).First();
        var order = new List<int> { hub };
        var k = 0;
        foreach (var p in g.Partners[hub].Where(set.Contains))
            if (k++ % 2 == 0) order.Add(p); else order.Insert(0, p);
        while (order.Count < members.Count)
        {
            var m = members.FirstOrDefault(m => !order.Contains(m) && g.Partners[m].Any(order.Contains), -1);
            if (m < 0) { order.AddRange(members.Where(x => !order.Contains(x))); break; }
            var at = order.IndexOf(g.Partners[m].First(order.Contains));
            if (at >= order.Count / 2.0) order.Add(m); else order.Insert(0, m);
        }
        return order;
    }

    // Left-to-right order of blocks in each layer. Start from a depth-first walk down from
    // the oldest families (keeps each family's descendants together), alternate barycentre
    // sweeps down and up, turning couples so each partner faces their own parents, then try
    // small changes one at a time. `cost` scores the drawing each order would give; the
    // cheapest wins.
    private static Dictionary<int, List<int>> OrderLayers(Graph g, List<int> comp, List<Block> blocks, Dictionary<int, int> blockOf, int[] years, Func<Dictionary<int, List<int>>, double, double[]?, (double Score, double[] X)> cost, Plan? plan, Parts? parts, bool again, Func<HashSet<int>, Parts, Dictionary<Guid, double>> solvePart)
    {
        var inComp = new HashSet<int>(comp);
        var rows = blocks.Select(b => b.Layer).Distinct().ToDictionary(l => l, _ => new List<int>());
        var layers = rows.Keys.Order().ToList();

        var childBlocks = blocks.Select(bl => bl.Members.SelectMany(m => g.Children[m]).Where(inComp.Contains)
            .OrderBy(ch => years[ch]).ThenBy(ch => ch).Select(ch => blockOf[ch]).Distinct().ToList()).ToList();
        var hasParent = blocks.Select(bl => bl.Members.Any(m => g.Parents[m].Any(inComp.Contains))).ToList();

        // An orphan sibling (no parents on the tree, only a Sibling link) follows the sibling
        // with the stronger place in the tree: one with parents, else one with children, else
        // the first in canonical order. Followers sit right after their leader in every order
        // tried, so Bill marrying can't land his couple on the far side of Ray's family.
        var sibBlocks = blocks.Select((bl, b) => bl.Members.SelectMany(m => g.Siblings[m]).Where(inComp.Contains)
            .Select(s => blockOf[s]).Where(sb => sb != b).Distinct().Order().ToList()).ToList();
        (int, int, int) Strength(int b) => (hasParent[b] ? 1 : 0, childBlocks[b].Count > 0 ? 1 : 0, -b);
        var leader = Enumerable.Range(0, blocks.Count).Select(b => hasParent[b] ? -1
            : sibBlocks[b].Where(s => Strength(s).CompareTo(Strength(b)) > 0)
                .OrderByDescending(Strength).Select(s => (int?)s).FirstOrDefault() ?? -1).ToArray();
        var followers = Enumerable.Range(0, blocks.Count).Select(b => Enumerable.Range(0, blocks.Count)
            .Where(f => leader[f] == b).ToList()).ToList();

        var visited = new HashSet<int>();
        void Visit(int b)
        {
            if (!visited.Add(b)) return;
            rows[blocks[b].Layer].Add(b);
            foreach (var f in followers[b]) Visit(f);
            foreach (var cb in childBlocks[b]) Visit(cb);
        }
        for (var b = 0; b < blocks.Count; b++) if (!hasParent[b] && leader[b] < 0) Visit(b);
        for (var b = 0; b < blocks.Count; b++) Visit(b);

        var rowIndex = new int[blocks.Count];
        void Reindex() { foreach (var row in rows.Values) for (var k = 0; k < row.Count; k++) rowIndex[row[k]] = k; }

        // Puts each follower back beside its leader when the two share a layer: on the side
        // of the leader's block where their sibling sits (Morton beside his brother Ray, not
        // past Ray's wife Rose), else on the right.
        // A sibling in the middle of a block (Louis between his two wives) has no free side;
        // the follower takes the quieter end, the one whose descendants (and their partners)
        // reach less of the tree, so his sister doesn't land between Lillian and her son Ray's line.
        var reach = new Dictionary<int, int>();
        int Reach(int m)
        {
            if (reach.TryGetValue(m, out var r)) return r;
            var seen = new HashSet<int>();
            var stack = new Stack<int>(g.Children[m].Where(inComp.Contains));
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (!seen.Add(x)) continue;
                foreach (var p in g.Partners[x].Where(inComp.Contains)) seen.Add(p);
                foreach (var ch in g.Children[x].Where(inComp.Contains)) stack.Push(ch);
            }
            return reach[m] = seen.Count;
        }
        bool OnLeft(int f)
        {
            var mem = blocks[leader[f]].Members;
            var sib = mem.FindIndex(m => blocks[f].Members.Any(fm => g.Siblings[fm].Contains(m)));
            if (sib < 0) return false;
            if (mem.Count > 2 && sib * 2 == mem.Count - 1) return Reach(mem[0]) < Reach(mem[^1]);
            return sib < (mem.Count - 1) / 2.0;
        }
        var gathering = false;
        var eitherSide = false; // followers stay on whichever side of their leader they stand now
        List<int> Glue(List<int> row)
        {
            if (!gathering && !row.Any(b => leader[b] >= 0)) return row;
            var inRow = row.ToHashSet();
            bool Glued(int b) => leader[b] >= 0 && inRow.Contains(leader[b]);
            var result = new List<int>();
            void Put(int b)
            {
                var mine = followers[b].Where(inRow.Contains).ToList();
                if (eitherSide)
                {
                    // In the order they stand in, so that one can move past another too.
                    var at = row.IndexOf(b);
                    foreach (var f in row.Where((f, k) => k < at && mine.Contains(f))) Put(f);
                    result.Add(b);
                    foreach (var f in row.Where((f, k) => k > at && mine.Contains(f))) Put(f);
                    return;
                }
                foreach (var f in Enumerable.Reverse(mine).Where(OnLeft)) Put(f);
                result.Add(b);
                foreach (var f in mine.Where(f => !OnLeft(f))) Put(f);
            }
            foreach (var b in row.Where(b => !Glued(b))) Put(b);
            return gathering ? Gather(result) : result;
        }

        // Keeps each parent's children together (layout v3, 2026-12-17). Only a starting
        // point since 2026-12-18: the search also starts without it, and the drawing's score
        // decides. Barycentres don't care who stands between two siblings, so Ida landed between Ray and
        // his half-brothers William and Morton, and Mitchell and Bruce between sisters Sarah
        // and Ellen. For every parent whose children share this row, anyone standing between
        // the first and last of them moves to just outside the group, on the nearer side, with
        // the blocks glued to them (a partner is already in their block; an orphan sibling
        // follows its leader). A block glued to a leader outside the move stays put, as does
        // one in the group. Passes repeat because moving one stranger can put it between another
        // family's children; the limit stops two families that want the same slot from looping.
        List<int> Gather(List<int> row)
        {
            var inRow = row.ToHashSet();
            var groups = comp
                .Select(p => g.Children[p].Where(inComp.Contains).Select(c => blockOf[c]).Where(inRow.Contains).Distinct().Order().ToList())
                .Where(k => k.Count >= 2)
                .DistinctBy(k => string.Join(",", k))
                .OrderBy(k => k.Count).ThenBy(k => k[0])
                .ToList();
            if (groups.Count == 0) return row;

            List<int> Chain(int b)
            {
                var chain = new List<int> { b };
                for (var i = 0; i < chain.Count; i++)
                    chain.AddRange(followers[chain[i]].Where(inRow.Contains).Where(f => !chain.Contains(f)));
                return chain;
            }

            var result = row.ToList();
            for (var pass = 0; pass < 3 * groups.Count; pass++)
            {
                var moved = false;
                foreach (var group in groups)
                {
                    var members = group.ToHashSet();
                    var at = group.Select(x => result.IndexOf(x)).ToList();
                    var (lo, hi) = (at.Min(), at.Max());
                    for (var i = lo + 1; i < hi && !moved; i++)
                    {
                        var b = result[i];
                        if (members.Contains(b) || (leader[b] >= 0 && inRow.Contains(leader[b]))) continue;
                        var unit = Chain(b);
                        if (unit.Any(members.Contains)) continue;
                        var spots = unit.Select(x => result.IndexOf(x)).Order().ToList();
                        if (spots[^1] - spots[0] != spots.Count - 1) continue; // not one run; leave it
                        if (spots[0] <= lo || spots[^1] >= hi) continue;       // part of it sits outside the group
                        var ordered = spots.Select(s => result[s]).ToList();
                        result.RemoveRange(spots[0], spots.Count);
                        var first = group.Select(x => result.IndexOf(x)).Min();
                        var last = group.Select(x => result.IndexOf(x)).Max();
                        // Nearer end of the group: before its first child, or after its last.
                        result.InsertRange(i - lo <= hi - i ? first : last + 1, ordered);
                        moved = true;
                    }
                    if (moved) break;
                }
                if (!moved) break;
            }
            return result;
        }
        void GlueAll()
        {
            foreach (var l in layers) rows[l] = Glue(rows[l]);
            Reindex();
        }
        GlueAll();

        double Pos(int b) => (rowIndex[b] + 0.5) / rows[blocks[b].Layer].Count;
        double MPos(int m)
        {
            var bl = blocks[blockOf[m]];
            return Pos(blockOf[m]) + (bl.Members.IndexOf(m) - (bl.Members.Count - 1) / 2.0) * 0.001;
        }
        int[][] RelativesOf(List<int>[] of) => [.. blocks.Select(bl => bl.Members.SelectMany(m => of[m]).Where(inComp.Contains).ToArray())];
        var (parentsOf, childrenOf) = (RelativesOf(g.Parents), RelativesOf(g.Children));
        double Bary(int b, bool up)
        {
            var rel = (up ? parentsOf : childrenOf)[b];
            if (rel.Length == 0) return Pos(b);
            double sum = 0;
            foreach (var m in rel) sum += MPos(m);
            return sum / rel.Length;
        }

        void Orient()
        {
            for (var b = 0; b < blocks.Count; b++)
            {
                var mem = blocks[b].Members;
                if (mem.Count < 2) continue;
                double score = 0;
                for (var k = 0; k < mem.Count; k++)
                {
                    var m = mem[k];
                    var half = k - (mem.Count - 1) / 2.0;
                    var ps = g.Parents[m].Where(inComp.Contains).ToList();
                    if (ps.Count > 0) score += (ps.Average(MPos) - Pos(b)) * half;
                    // Each child pulls their own parents' end of the block towards them: Ray, son
                    // of Louis + Lillian in [Libby, Louis, Lillian], turns the block so Lillian
                    // faces Ray. A child of the whole couple pulls neither way.
                    foreach (var ch in g.Children[m].Where(inComp.Contains))
                    {
                        var inBlock = g.Parents[ch].Where(mem.Contains).ToList();
                        var centre = inBlock.Average(p => mem.IndexOf(p) - (mem.Count - 1) / 2.0);
                        score += (MPos(ch) - Pos(b)) * centre / inBlock.Count;
                    }
                    // A partner with an orphan sibling following this block faces right, so the
                    // sibling (and later their own marriage) grows outward instead of pushing
                    // the couple over. Small, so parents and children decide first.
                    if (followers[b].Any(f => blocks[f].Members.Any(fm => g.Siblings[fm].Contains(m)))) score += 1e-6 * half;
                }
                if (score < -1e-9) mem.Reverse();

                // A partner with no other relatives here who can't sit beside their spouse
                // anyway (Pat's third wife Casey, past Alex) goes on the right end, so turning
                // the block for the children never moves them to the left and pushes the
                // whole tree over.
                if (mem.Count > 2)
                {
                    bool Loose(int m) => !g.Parents[m].Concat(g.Children[m]).Concat(g.Siblings[m]).Any(inComp.Contains);
                    bool BesidePartner(int k) =>
                        (k > 0 && g.Partners[mem[k]].Contains(mem[k - 1])) || (k + 1 < mem.Count && g.Partners[mem[k]].Contains(mem[k + 1]));
                    var moving = mem.Where((m, k) => k < mem.Count - 1 && Loose(m) && !BesidePartner(k)).ToList();
                    foreach (var m in moving) { mem.Remove(m); mem.Add(m); }
                }
            }
        }

        Order Snapshot(double score) =>
            (score, rows.ToDictionary(kv => kv.Key, kv => kv.Value.ToList()), blocks.Select(bl => bl.Members.ToList()).ToList());
        void Load(Order from)
        {
            for (var b = 0; b < blocks.Count; b++) { blocks[b].Members.Clear(); blocks[b].Members.AddRange(from.Members[b]); }
            foreach (var l in layers) { rows[l].Clear(); rows[l].AddRange(from.Rows[l]); }
            Reindex();
        }
        var start = Snapshot(0);
        var best = Snapshot(double.MaxValue);
        var tries = SearchTries;
        // Different moves often land on the same arrangement, so each is drawn only once.
        var scores = new Dictionary<ulong, double>();
        ulong Arrangement()
        {
            var hash = 14695981039346656037UL;
            void Add(int v) => hash = (hash ^ (uint)(v + 2)) * 1099511628211UL;
            foreach (var l in layers)
            {
                foreach (var b in rows[l]) foreach (var m in blocks[b].Members) Add(m);
                Add(-1);
            }
            return hash;
        }
        bool Keep()
        {
            var arrangement = Arrangement();
            if (!scores.TryGetValue(arrangement, out var score))
            {
                tries--;
                scores[arrangement] = score = cost(rows, double.MaxValue, null).Score;
            }
            if (score >= best.Score - MinGain) return false;
            best = Snapshot(score);
            return true;
        }
        void SortBy(int l, bool up)
        {
            var row = rows[l];
            var (at, order) = (new double[row.Count], row.ToArray());
            for (var k = 0; k < order.Length; k++) at[k] = Bary(order[k], up);
            // Insertion sort: rows are short, nearly in order, and equals must keep their order.
            for (var k = 1; k < order.Length; k++)
            {
                var (v, b) = (at[k], order[k]);
                var j = k - 1;
                for (; j >= 0 && at[j] > v; j--) (at[j + 1], order[j + 1]) = (at[j], order[j]);
                (at[j + 1], order[j + 1]) = (v, b);
            }
            rows[l] = Glue([.. order]);
            for (var k = 0; k < rows[l].Count; k++) rowIndex[rows[l][k]] = k;
        }

        // Whole branches: everyone reached through one parent-child or sibling link when cutting
        // it splits the tree, the smaller side. Moving a branch one block at a time makes every
        // step on the way score worse, so on a 150-person tree the search left a whole family
        // standing between a wife and her husband's parents (2026-12-27).
        var links = Enumerable.Range(0, blocks.Count).Select(_ => new HashSet<int>()).ToList();
        void Link(int a, int b) { if (a != b) { links[a].Add(b); links[b].Add(a); } }
        for (var b = 0; b < blocks.Count; b++)
        {
            foreach (var c in childBlocks[b]) Link(b, c);
            // Brothers and sisters with a parent here already hang from that parent; linking them to
            // each other too would leave no branch that a single cut can free.
            foreach (var m in blocks[b].Members)
                foreach (var s in g.Siblings[m].Where(s => inComp.Contains(s) && !g.Parents[s].Intersect(g.Parents[m]).Any())) Link(b, blockOf[s]);
        }
        var branches = new List<HashSet<int>>();
        var joins = new List<(int Top, int From)>(); // the branch's own end of that link, and the other end
        for (var a = 0; a < blocks.Count; a++)
            foreach (var b in links[a].Where(b => b > a).Order())
            {
                var part = new HashSet<int> { a };
                var stack = new Stack<int>(part);
                while (stack.Count > 0)
                {
                    var at = stack.Pop();
                    foreach (var n in links[at])
                        if (!(at == a && n == b) && part.Add(n)) stack.Push(n);
                }
                if (part.Contains(b)) continue; // joined some other way too
                var flip = part.Count * 2 > blocks.Count;
                if (flip) part = [.. Enumerable.Range(0, blocks.Count).Where(n => !part.Contains(n))];
                branches.Add(part);
                joins.Add(flip ? (b, a) : (a, b));
            }
        if (plan is not null)
        {
            var shown = Snapshot(double.MaxValue);
            var pool = new List<(Order Order, double[] X)>();
            foreach (var places in plan.Shown)
            {
                Load(start);
                var added = PutBack(places);
                best = Snapshot(cost(rows, double.MaxValue, null).Score);
                FitIn(added);
                if (best.Score < shown.Score) shown = best;
                if (plan.Rounds > 0) AddTo(pool, best);
            }
            if (shown.Score < double.MaxValue)
            {
                if (plan.Rounds > 0) Search(pool, plan.Rounds, new Parts(plan.Seed, plan.Tick));
                var found = plan.Rounds > 0 ? pool[0].Order : shown;
                plan.ShownScore += shown.Score;
                plan.Score += found.Score;
                foreach (var (_, x) in pool) plan.Pools[^1].Add(comp.ToDictionary(m => g.People[m].Id, m => x[m]));
                Load(shown);
                cost(rows, double.MaxValue, null);
                plan.ShownTangles += plan.CountTangles();
                Load(found);
                cost(rows, double.MaxValue, null);
                plan.Tangles += plan.CountTangles();
                return rows;
            }
        }
        if (parts is not null)
        {
            Load(ArrangePart(parts));
            return rows;
        }
        if (again)
        {
            // Somebody is waiting, so a short search. Always the same one, for the same tree every time.
            var pool = new List<(Order Order, double[] X)>();
            Search(pool, QuickRounds, new Parts(1, null, QuickDraws));
            Load(pool[0].Order);
            return rows;
        }

        // Rows and couples in the order of a kept drawing. Whoever it doesn't know goes after their
        // brothers and sisters, else by their parents, children or partner. Returns the blocks with
        // someone new in them.
        List<int> PutBack(IReadOnlyDictionary<Guid, double> places)
        {
            double? At(int m) => places.TryGetValue(g.People[m].Id, out var x) ? x : null;
            var at = new double?[blocks.Count];
            var added = new List<int>();
            for (var b = 0; b < blocks.Count; b++)
            {
                var members = blocks[b].Members;
                var known = members.Where(m => At(m) is not null).ToList();
                if (known.Count < members.Count) added.Add(b);
                if (known.Count == 0) continue;
                at[b] = known.Average(m => At(m)!.Value);
                if (known.Count == members.Count) blocks[b].Members = [.. members.OrderBy(m => At(m))];
                else if (At(known[0]) > At(known[^1])) members.Reverse();
            }
            double? Mean(IEnumerable<int> others)
            {
                var known = others.Select(m => at[blockOf[m]]).OfType<double>().ToList();
                return known.Count > 0 ? known.Average() : null;
            }
            for (var again = true; again;)
            {
                again = false;
                foreach (var b in added.Where(b => at[b] is null))
                {
                    var members = blocks[b].Members;
                    var parents = members.SelectMany(m => g.Parents[m]).Where(inComp.Contains).ToList();
                    var siblings = parents.SelectMany(p => g.Children[p]).Concat(members.SelectMany(m => g.Siblings[m]))
                        .Where(inComp.Contains).Select(m => at[blockOf[m]]).OfType<double>().ToList();
                    at[b] = siblings.Count > 0 ? siblings.Max() + 1 : Mean(parents) ?? Mean(members.SelectMany(m => g.Children[m]).Where(inComp.Contains));
                    again |= at[b] is not null;
                }
            }
            foreach (var l in layers) rows[l] = [.. Enumerable.Range(0, blocks.Count).Where(b => blocks[b].Layer == l).OrderBy(b => at[b] ?? double.MaxValue).ThenBy(b => b)];
            Reindex();
            eitherSide = true;
            GlueAll();
            return added;
        }

        // Tries each newcomer in every place along their row, both ways round, moving nobody else.
        void FitIn(List<int> added)
        {
            foreach (var b in added)
                for (var to = 0; to < best.Rows[blocks[b].Layer].Count; to++)
                    foreach (var turn in new[] { false, true })
                    {
                        if (turn && blocks[b].Members.Count < 2) continue;
                        Load(best);
                        var row = rows[blocks[b].Layer];
                        row.Remove(b);
                        row.Insert(to, b);
                        if (turn) blocks[b].Members.Reverse();
                        Reindex();
                        GlueAll();
                        Keep();
                    }
        }

        // Two starting points, each swept down and up by barycentre: as they fall, and with
        // each parent's children gathered. Every order met is drawn and scored.
        List<Order> Sweep()
        {
            eitherSide = false;
            var swept = new List<Order>();
            foreach (var gather in new[] { false, true })
            {
                gathering = gather;
                best.Score = double.MaxValue;
                Load(start);
                GlueAll();
                Orient();
                GlueAll(); // a couple that turned moves its follower to the other side; score what's drawn
                Keep();
                for (var it = 0; it < OrderingIterations; it++)
                {
                    foreach (var l in layers.Skip(1)) SortBy(l, up: true);
                    Orient();
                    GlueAll();
                    Keep();
                    foreach (var l in Enumerable.Reverse(layers).Skip(1)) SortBy(l, up: false);
                    Orient();
                    GlueAll();
                    Keep();
                }
                if (best.Score < double.MaxValue) swept.Add(best);
            }
            gathering = false;
            return swept;
        }

        // Then small changes to the best order from each start, each kept only if the drawing gets better:
        // turn a couple round, or move a block along its row. One move often needs the rows
        // below or above to follow, so each is tried as it is and with those re-sorted.
        bool Try(Action move, int layer)
        {
            for (var variant = 0; variant < 4 && tries > 0; variant++)
            {
                Load(best);
                move();
                GlueAll();
                if ((variant & 1) != 0)
                    foreach (var l in layers.Where(l => l > layer)) SortBy(l, up: true);
                if ((variant & 2) != 0)
                    foreach (var l in Enumerable.Reverse(layers).Where(l => l < layer)) SortBy(l, up: false);
                if (Keep()) return true;
            }
            return false;
        }
        // Lifts a branch out and sets it down at one place across the tree, as it is or turned
        // round. No place: turned where it stands.
        void MoveBranch(HashSet<int> branch, bool turn, double? place, double[] centre)
        {
            foreach (var l in layers)
            {
                var mine = rows[l].Where(branch.Contains).ToList();
                if (mine.Count == 0) continue;
                if (turn) mine.Reverse();
                if (place is null)
                {
                    var next = 0;
                    rows[l] = [.. rows[l].Select(b => branch.Contains(b) ? mine[next++] : b)];
                }
                else
                {
                    var rest = rows[l].Where(b => !branch.Contains(b)).ToList();
                    rows[l] = [.. rest.Where(b => centre[b] < place), .. mine, .. rest.Where(b => centre[b] >= place)];
                }
            }
            if (turn) foreach (var b in branch) blocks[b].Members.Reverse();
            Reindex();
        }

        // Sets a branch down right beside another one, in every row the two share; in the other rows,
        // level with that branch's edge.
        void MoveBeside(HashSet<int> branch, HashSet<int> other, bool turn, bool before, double[] centre)
        {
            var edge = other.Where(b => !branch.Contains(b)).Select(b => centre[b]).DefaultIfEmpty(0);
            var place = before ? edge.Min() : edge.Max();
            foreach (var l in layers)
            {
                var mine = rows[l].Where(branch.Contains).ToList();
                if (mine.Count == 0) continue;
                if (turn) mine.Reverse();
                var rest = rows[l].Where(b => !branch.Contains(b)).ToList();
                var at = before ? rest.FindIndex(other.Contains) : rest.FindLastIndex(other.Contains) + 1;
                if (before ? at < 0 : at == 0) at = rest.Count(b => centre[b] < place);
                rest.InsertRange(at, mine);
                rows[l] = rest;
            }
            if (turn) foreach (var b in branch) blocks[b].Members.Reverse();
            Reindex();
        }

        void Improve()
        {
            for (var improved = true; improved && tries > 0;)
            {
                improved = false;
                for (var b = 0; b < blocks.Count; b++)
                {
                    var (block, layer) = (b, blocks[b].Layer);
                    if (blocks[b].Members.Count > 1) improved |= Try(() => blocks[block].Members.Reverse(), layer);
                    if (leader[b] >= 0 && best.Rows[layer].Contains(leader[b])) continue; // moves with its leader
                    for (var to = 0; to < best.Rows[layer].Count; to++)
                    {
                        if (best.Rows[layer].IndexOf(b) == to) continue;
                        var target = to;
                        improved |= Try(() => { rows[layer].Remove(block); rows[layer].Insert(target, block); }, layer);
                    }
                }
            }
        }
        // The search for large trees and for the background (2026-12-27). Changing a whole large tree a
        // little at a time never gets the big things right, such as which family stands left of which. So
        // each round either cuts the family in two, arranges each part on its own (cutting it again
        // while it is large) and joins them, or puts a branch from one good drawing into another. The best
        // few drawings, all different, are kept in `pool`, best first.
        void Search(List<(Order Order, double[] X)> pool, int rounds, Parts how)
        {
            if (branches.Count == 0)
            {
                if (pool.Count == 0) AddTo(pool, start with { Score = double.MaxValue });
                return;
            }
            var crowded = Crowded();
            for (var round = 0; round < rounds; round++)
            {
                var next = how with { Seed = how.Seed + round };
                var random = new Random(next.Seed);
                var kind = pool.Count > 0 ? random.Next(100) : 100;
                AddTo(pool, kind < RegroupShare && crowded.Count > 0 ? Regroup(pool, crowded, random, next)
                    : kind < 85 && pool.Count > 2 ? Combine(pool, random, next) : ArrangePart(next));
            }
        }

        void AddTo(List<(Order Order, double[] X)> pool, Order order)
        {
            if (pool.Any(p => Math.Abs(p.Order.Score - order.Score) < 1)) return; // the same drawing, or its mirror image
            Load(order);
            pool.Add((order, [.. cost(rows, double.MaxValue, null).X]));
            pool.Sort((a, b) => a.Order.Score.CompareTo(b.Order.Score));
            if (pool.Count > PoolSize) pool.RemoveAt(PoolSize);
        }

        Order ArrangePart(Parts how)
        {
            var draws = how.Draws * comp.Count;
            if (comp.Count > SmallPart && branches.Count > 0)
                return Rearrange(Join(how), 2, draws, PartWander, how.Seed, how.Tick);
            best = Sweep().MinBy(s => s.Score);
            tries = SearchTries / 3;
            Improve();
            return branches.Count > 0 ? Rearrange(best, 2, draws, PartWander, how.Seed, how.Tick) : best;
        }

        // The family cut in two at one of the links that split it most evenly, each part arranged on its
        // own, then set side by side: either way round, at whatever distance draws best.
        Order Join(Parts how)
        {
            int People(HashSet<int> part) => part.Sum(b => blocks[b].Members.Count);
            var even = Enumerable.Range(0, branches.Count).OrderByDescending(k => People(branches[k])).ThenBy(k => k).Take(3).ToList();
            var at = even[new Random(how.Seed).Next(even.Count)];
            var (cut, (top, from)) = (branches[at], joins[at]);
            Dictionary<Guid, double> Solve(bool inside, int seed) => solvePart(
                [.. Enumerable.Range(0, blocks.Count).Where(b => cut.Contains(b) == inside).SelectMany(b => blocks[b].Members)], how with { Seed = seed });
            var (one, two) = (Solve(true, how.Seed * 2 + 1), Solve(false, how.Seed * 2 + 2));
            double Middle(Dictionary<Guid, double> of, int b) => blocks[b].Members.Average(m => of[g.People[m].Id]);
            var (oneAt, twoAt) = (Middle(one, top), Middle(two, from));
            var reach = one.Values.Max() - one.Values.Min() + two.Values.Max() - two.Values.Min();
            var joined = start with { Score = double.MaxValue };
            foreach (var turn in new[] { 1, -1 })
                for (var by = -reach; by <= reach; by += 160)
                {
                    how.Tick?.Invoke();
                    var places = two.ToDictionary(kv => kv.Key, kv => kv.Value - twoAt);
                    foreach (var (id, x) in one) places[id] = turn * (x - oneAt) + by;
                    Load(start);
                    PutBack(places);
                    var score = cost(rows, joined.Score, null).Score;
                    if (score < joined.Score) joined = Snapshot(score);
                }
            return joined;
        }

        // The couples with three or more families beside them, most crowded first, and those families: his
        // brothers', hers, and the one a daughter married into. There are only two sides, so which family
        // stands where decides most of the drawing, and small steps hardly ever get from one order to another.
        List<(int Hub, List<HashSet<int>> Families)> Crowded()
        {
            var found = new List<(int Hub, List<HashSet<int>> Families, int Third)>();
            for (var hub = 0; hub < blocks.Count; hub++)
            {
                if (links[hub].Count < 3) continue;
                var seen = new HashSet<int> { hub };
                var families = new List<HashSet<int>>();
                foreach (var first in links[hub].Order())
                {
                    if (!seen.Add(first)) continue;
                    var family = new HashSet<int> { first };
                    var stack = new Stack<int>(family);
                    while (stack.Count > 0)
                        foreach (var n in links[stack.Pop()])
                            if (seen.Add(n)) { family.Add(n); stack.Push(n); }
                    families.Add(family);
                }
                families = [.. families.OrderByDescending(f => f.Count)];
                if (families.Count >= 3 && families[2].Count >= 3) found.Add((hub, families, families[2].Count));
            }
            return [.. found.OrderByDescending(f => f.Third).ThenBy(f => f.Hub).Take(6).Select(f => (f.Hub, f.Families))];
        }

        // The families round one crowded couple set side by side in many orders, each as it was or turned
        // round. Its small families, such as a childless daughter's, stay below it. The best is improved.
        Order Regroup(List<(Order Order, double[] X)> pool, List<(int Hub, List<HashSet<int>> Families)> crowded, Random random, Parts how)
        {
            var x = pool[random.Next(pool.Count)].X;
            var (_, families) = crowded[random.Next(100) < 85 ? 0 : random.Next(crowded.Count)];
            var large = families.Take(5).Where(f => f.Count >= 3).ToList();
            var home = Enumerable.Range(0, blocks.Count).Except(large.SelectMany(f => f)).ToHashSet();
            List<HashSet<int>> sets = [home, .. large];
            var members = sets.Select(set => set.SelectMany(b => blocks[b].Members).ToList()).ToList();
            var edges = members.Select(of => (Left: of.Min(m => x[m]), Right: of.Max(m => x[m]))).ToList();
            var orders = new Dictionary<string, Order>(); // the best found for each order, a mirror image counting as the same
            for (var turn = 0; turn < Regroupings; turn++)
            {
                how.Tick?.Invoke();
                var places = new Dictionary<Guid, double>();
                var at = 0.0;
                var order = Enumerable.Range(0, sets.Count).OrderBy(_ => random.Next()).ToList();
                foreach (var k in order)
                {
                    var (left, right) = edges[k];
                    var turned = random.Next(2) == 0;
                    foreach (var m in members[k]) places[g.People[m].Id] = at + (turned ? right - x[m] : x[m] - left);
                    at += right - left + NodeSpacingX;
                }
                Load(start);
                PutBack(places);
                var key = string.Join(",", order[0] < order[^1] ? order : Enumerable.Reverse(order));
                var toBeat = orders.TryGetValue(key, out var known) ? known.Score : double.MaxValue;
                var score = cost(rows, toBeat, null).Score;
                if (score < toBeat) orders[key] = Snapshot(score);
            }
            // Which way round the families stand, the mirror image being the same.
            string Standing(double[] at)
            {
                var order = Enumerable.Range(0, sets.Count).OrderBy(k => members[k].Average(m => at[m])).ToList();
                return string.Join(",", order[0] < order[^1] ? order : Enumerable.Reverse(order));
            }
            // Before it is improved, the best is nearly always the order the drawing had already, so each of
            // the better ones is improved a little before choosing between them.
            var tidied = orders.Values.OrderBy(o => o.Score).Take(BestOrders).ToList()
                .Select(o => Rearrange(o, 1, how.Draws * comp.Count / 3, PartWander, random.Next(), how.Tick, Standing))
                .OrderBy(o => o.Score).ToList();
            var fresh = tidied.Where(o => pool.All(p => Math.Abs(p.Order.Score - o.Score) >= 1)).Append(tidied[0]).First();
            return Rearrange(fresh, 1, how.Draws * comp.Count, PairWander, random.Next(), how.Tick);
        }

        // A branch as one drawing has it, set into another in place of its own (or everything but the
        // branch), as it was or turned round, there or a little to one side.
        Order Combine(List<(Order Order, double[] X)> pool, Random random, Parts how)
        {
            var into = random.Next(pool.Count);
            var other = (into + 1 + random.Next(pool.Count - 1)) % pool.Count;
            var (x, xOther) = (pool[into].X, pool[other].X);
            double Middle(double[] of, int b) => blocks[b].Members.Average(m => of[m]);
            var combined = pool[into].Order with { Score = double.MaxValue };
            for (var cuts = 0; cuts < 6; cuts++)
            {
                var k = random.Next(branches.Count);
                var inside = random.Next(2) == 0;
                if (branches[k].Count < 3) continue;
                var (here, there) = (Middle(x, joins[k].From), Middle(xOther, joins[k].From));
                foreach (var turn in new[] { 1, -1 })
                    foreach (var by in new[] { 0, -160, 160, -400, 400, -900, 900 })
                    {
                        how.Tick?.Invoke();
                        var places = new Dictionary<Guid, double>();
                        for (var b = 0; b < blocks.Count; b++)
                            foreach (var m in blocks[b].Members)
                                places[g.People[m].Id] = branches[k].Contains(b) == inside ? here + by + turn * (xOther[m] - there) : x[m];
                        Load(start);
                        PutBack(places);
                        var score = cost(rows, combined.Score, null).Score;
                        if (score < combined.Score && !pool.Any(p => Math.Abs(p.Order.Score - score) < 1)) combined = Snapshot(score);
                    }
            }
            if (combined.Score == double.MaxValue) combined = pool[into].Order;
            return Rearrange(combined, 1, how.Draws * comp.Count, PairWander, random.Next(), how.Tick);
        }

        // Changes a drawing a step at a time, mostly by moving whole branches. It wanders: a change that
        // scores worse is sometimes kept, less and less often, since two families can need several
        // moves to change places. The random numbers have a fixed seed and the length is counted in
        // drawings, not seconds, so a family always gets the same tree, on any machine.
        Order Rearrange(Order from, int rounds, int draws, double wander, int seed, Action? tick, Func<double[], string>? hold = null)
        {
            double[] Centres(double[] x) => [.. blocks.Select(bl => bl.Members.Average(m => x[m]))];
            eitherSide = true;
            var random = new Random(seed);
            // Pairs of branches joined to the same block, such as two brothers and their families.
            var pairs = (from a in Enumerable.Range(0, joins.Count)
                         from b in Enumerable.Range(0, joins.Count)
                         where a != b && joins[a].From == joins[b].From && !branches[a].Overlaps(branches[b])
                         select (branches[a], branches[b])).ToList();
            var found = from;
            for (var round = 0; round < rounds; round++)
            {
                Load(found);
                var now = found;
                var here = Arrangement();
                var x = cost(rows, double.MaxValue, null).X;
                var centre = Centres(x);
                var held = hold?.Invoke(x);
                // Every row in the order these places give.
                void Reorder(Func<int, double> place)
                {
                    foreach (var l in layers) rows[l] = [.. rows[l].OrderBy(place)];
                    Reindex();
                }
                for (var draw = 0; draw < draws; draw++)
                {
                    tick?.Invoke();
                    Load(now);
                    var k = random.Next(branches.Count);
                    var branch = branches[k];
                    var kind = random.Next(100);
                    if (kind < 10) // beside any other branch
                    {
                        var other = branches[random.Next(branches.Count)];
                        if (branch.IsSupersetOf(other)) continue;
                        MoveBeside(branch, other, random.Next(2) == 0, random.Next(2) == 0, centre);
                    }
                    else if (kind < 15) MoveBranch(branch, random.Next(2) == 0, centre[random.Next(blocks.Count)] + random.Next(2) - 0.5, centre);
                    else if (kind < 25) MoveBranch(branch, true, null, centre);
                    else if (kind < 40) blocks[random.Next(blocks.Count)].Members.Reverse();
                    else if (kind < 50) // one block along its row
                    {
                        var b = random.Next(blocks.Count);
                        var row = rows[blocks[b].Layer];
                        var to = Math.Clamp(row.IndexOf(b) + random.Next(-4, 5), 0, row.Count - 1);
                        row.Remove(b);
                        row.Insert(to, b);
                        Reindex();
                    }
                    else if (kind < 70 && pairs.Count > 0) // beside a branch joined to the same block
                    {
                        var (one, two) = pairs[random.Next(pairs.Count)];
                        MoveBeside(one, two, random.Next(3) == 0, random.Next(2) == 0, centre);
                    }
                    else if (kind < 75) // a little to one side
                    {
                        var by = (random.NextDouble() - 0.5) * 320 * random.Next(1, 8);
                        Reorder(b => centre[b] + (branch.Contains(b) ? by : 0));
                    }
                    else if (kind < 90 && pairs.Count > 0) // two branches change places
                    {
                        var (one, two) = pairs[random.Next(pairs.Count)];
                        var by = two.Average(b => centre[b]) - one.Average(b => centre[b]);
                        Reorder(b => centre[b] + (one.Contains(b) ? by : two.Contains(b) ? -by : 0));
                    }
                    else // swung over to the other side of where it joins the rest
                    {
                        var hinge = centre[random.Next(2) == 0 ? joins[k].Top : joins[k].From];
                        Reorder(b => branch.Contains(b) ? 2 * hinge - centre[b] : centre[b]);
                        foreach (var b in branch) blocks[b].Members.Reverse();
                    }
                    GlueAll();
                    if (random.Next(100) < 40)
                    {
                        var layer = layers[random.Next(layers.Count)];
                        if (random.Next(2) == 0) foreach (var l in layers.Where(l => l > layer)) SortBy(l, up: true);
                        else foreach (var l in Enumerable.Reverse(layers).Where(l => l < layer)) SortBy(l, up: false);
                    }
                    var there = Arrangement();
                    if (there == here) continue;
                    // How much worse it may be: much at first, almost nothing at the end.
                    var limit = now.Score - wander * Math.Pow(Cooling, (double)draw / draws) * Math.Log(1 - random.NextDouble());
                    var (score, places) = cost(rows, limit, x);
                    if (score > limit || (hold is not null && hold(places) != held)) continue;
                    (now, here, centre, x) = (Snapshot(score), there, Centres(places), places);
                    if (score < found.Score) found = now;
                }
            }
            return found;
        }

        // A large tree gets a second search (v6, 2026-12-27) that mostly moves whole branches,
        // because Improve runs out of tries long before it runs out of ideas. It wanders: a change
        // that scores a little worse is sometimes kept, less and less often, since two families can
        // need several moves to change places. Several rounds, each from the best so far, did better
        // than one long one. The random numbers have a fixed seed and the length is counted in
        // drawings, not seconds, so a family always gets the same tree, on any machine.
        Order MoveBranches(Order from, int rounds, int seed)
        {
            double[] Centres(double[] x) => [.. blocks.Select(bl => bl.Members.Average(m => x[m]))];
            eitherSide = false;
            var larger = branches.Where(b => b.Count > 1).ToList();
            var random = new Random(seed);
            var found = from;
            for (var round = 0; round < rounds; round++)
            {
                Load(found);
                var now = found;
                var here = Arrangement();
                var centre = Centres(cost(rows, double.MaxValue, null).X);
                for (var draw = 0; draw < LargeTries; draw++)
                {
                    Load(now);
                    var branch = larger[random.Next(larger.Count)];
                    var kind = random.Next(100);
                    if (kind < 30)
                    {
                        var other = larger[random.Next(larger.Count)];
                        if (branch.IsSupersetOf(other)) continue;
                        MoveBeside(branch, other, random.Next(2) == 0, random.Next(2) == 0, centre);
                    }
                    else if (kind < 50) MoveBranch(branch, random.Next(2) == 0, centre[random.Next(blocks.Count)] + random.Next(2) - 0.5, centre);
                    else if (kind < 60) MoveBranch(branch, true, null, centre);
                    else if (kind < 70) blocks[random.Next(blocks.Count)].Members.Reverse();
                    else
                    {
                        var b = random.Next(blocks.Count);
                        var row = rows[blocks[b].Layer];
                        var to = Math.Clamp(row.IndexOf(b) + random.Next(-4, 5), 0, row.Count - 1);
                        row.Remove(b);
                        row.Insert(to, b);
                        Reindex();
                    }
                    GlueAll();
                    if (random.Next(100) < 40)
                    {
                        var layer = layers[random.Next(layers.Count)];
                        if (random.Next(2) == 0) foreach (var l in layers.Where(l => l > layer)) SortBy(l, up: true);
                        else foreach (var l in Enumerable.Reverse(layers).Where(l => l < layer)) SortBy(l, up: false);
                    }
                    var there = Arrangement();
                    if (there == here) continue;
                    // How much worse it may be: up to a few hundred at first, almost nothing at the end.
                    var limit = now.Score - Wander * Math.Pow(0.02, (double)draw / LargeTries) * Math.Log(1 - random.NextDouble());
                    var (score, x) = cost(rows, limit, null);
                    if (score > limit) continue;
                    (now, here, centre) = (Snapshot(score), there, Centres(x));
                    if (score < found.Score) found = now;
                }
            }
            return found;
        }

        // Both starts are improved, not just the better one: small changes can't always get from
        // one to the other, and on the live tree (2026-12-24) the worse start ended up better. It
        // has to win clearly, though: many trees have two arrangements about as good, and adding
        // one child must not flip the tree from one to the other.
        var chosen = Snapshot(double.MaxValue);
        foreach (var from in Sweep().OrderBy(s => s.Score).ToList())
        {
            best = from;
            tries = SearchTries;
            Improve();
            if (best.Score < chosen.Score - ClearlyBetter) chosen = best;
        }
        if (comp.Count > LargeTree && branches.Any(b => b.Count > 1))
        {
            var rearranged = MoveBranches(chosen, LargeRounds, 1);
            if (rearranged.Score < chosen.Score * MuchBetter) chosen = rearranged;
        }
        Load(chosen);
        return rows;
    }

    // Which side of the anchor's family each person belongs to: -1 nearer the anchor's first
    // parent (canonical order), +1 nearer the second, 0 for a tie, no anchor, or an anchor
    // with fewer than two parents. Hop distances over every relation, never through the
    // anchor or the two parents' own partnership, as in the archived engine's
    // ComputeLineageSideDistances.
    private static int[] LineageSides(Graph g, Guid? anchorPersonId)
    {
        var side = new int[g.N];
        if (anchorPersonId is not { } aid || !g.Index.TryGetValue(aid, out var anchor) || g.Parents[anchor].Count < 2)
            return side;
        var (p1, p2) = (g.Parents[anchor][0], g.Parents[anchor][1]);
        int[] Hops(int from)
        {
            var dist = Enumerable.Repeat(int.MaxValue, g.N).ToArray();
            dist[from] = 0;
            var queue = new Queue<int>([from]);
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                foreach (var j in g.Parents[i].Concat(g.Children[i]).Concat(g.Partners[i]).Concat(g.Siblings[i]))
                {
                    if (j == anchor || dist[j] != int.MaxValue) continue;
                    if ((i == p1 && j == p2) || (i == p2 && j == p1)) continue;
                    dist[j] = dist[i] + 1;
                    queue.Enqueue(j);
                }
            }
            return dist;
        }
        var (d1, d2) = (Hops(p1), Hops(p2));
        for (var i = 0; i < g.N; i++) side[i] = d1[i] < d2[i] ? -1 : d2[i] < d1[i] ? 1 : 0;
        return side;
    }

    // Block left edges (bx) solved for: each child as close as possible to under the centre
    // of its parents, each set of parents over the centre of their children, subject to
    // "the block on the right starts at least (left block's width + NodeSpacingX) further
    // right". That constraint holds between neighbours in a layer and, in the second phase,
    // between any two blocks in different layers that overlap in height (their order taken
    // from the first phase). Blocks in different layers that don't overlap in height are
    // free to share the same X range: that is the packing the archived engine couldn't do.
    //
    // Each phase: relax towards the targets with constraints projected after each step,
    // then a forward pass in constraint order that makes every constraint hold, then
    // coordinate descent that only moves a block within the room its neighbours leave, so
    // the result always satisfies every constraint.
    //
    // Solved once per arrangement OrderLayers tries, so everything that doesn't depend on the
    // arrangement is worked out once, in plain arrays.
    private sealed class XSolver
    {
        private readonly int _people, _nb;
        private readonly List<Block> _blocks;
        private readonly int[] _blockOf;
        private readonly double[] _off, _bx, _width;
        private readonly int[][] _famParents, _famKids;
        private readonly (int F, int Child)[][] _asChild;
        private readonly (int F, double Share)[][] _asParent;
        private readonly (int Me, int Sib)[][] _siblings;
        private readonly bool[,] _collide;
        private readonly double[] _parentMean, _kidMean;
        private readonly int[][] _parentIn, _kidIn;
        private readonly List<(int L, int R, double D)> _cons = [];
        // For Glance.
        private readonly int[][] _collidesWith;
        private readonly List<int>[] _before, _behind;
        private readonly double[] _target, _middle, _glance, _groupAt;
        private readonly int[] _byMiddle, _groupSize;

        public XSolver(Graph g, List<Block> blocks, Dictionary<int, int> blockOf, List<Family> families)
        {
            (_people, _blocks, _nb) = (g.N, blocks, blocks.Count);
            (_target, _middle, _glance, _groupAt) = (new double[_nb], new double[_nb], new double[g.N], new double[_nb]);
            (_byMiddle, _groupSize) = (new int[_nb], new int[_nb]);
            (_before, _behind) = ([.. blocks.Select(_ => new List<int>())], [.. blocks.Select(_ => new List<int>())]);
            _blockOf = new int[g.N];
            Array.Fill(_blockOf, -1);
            foreach (var (m, b) in blockOf) _blockOf[m] = b;
            _off = new double[g.N];
            _bx = new double[_nb];
            _width = [.. blocks.Select(b => b.Width)];
            _famParents = [.. families.Select(f => f.Parents.ToArray())];
            _famKids = [.. families.Select(f => f.Children.ToArray())];

            (_parentMean, _kidMean) = (new double[families.Count], new double[families.Count]);
            int[][] FamiliesOf(int[][] people) => [.. Enumerable.Range(0, _nb)
                .Select(b => Enumerable.Range(0, people.Length).Where(f => people[f].Any(m => _blockOf[m] == b)).ToArray())];
            (_parentIn, _kidIn) = (FamiliesOf(_famParents), FamiliesOf(_famKids));

            var asChild = Enumerable.Range(0, _nb).Select(_ => new List<(int, int)>()).ToArray();
            var asParent = Enumerable.Range(0, _nb).Select(_ => new List<(int, double)>()).ToArray();
            for (var f = 0; f < families.Count; f++)
            {
                var parentBlocks = _famParents[f].Select(p => _blockOf[p]).ToList();
                foreach (var ch in _famKids[f])
                    if (!parentBlocks.Contains(_blockOf[ch])) asChild[_blockOf[ch]].Add((f, ch));
                foreach (var b in parentBlocks.Distinct())
                    if (_famKids[f].All(ch => _blockOf[ch] != b))
                        asParent[b].Add((f, parentBlocks.Count(p => p == b) / (double)parentBlocks.Count));
            }
            _asChild = [.. asChild.Select(l => l.ToArray())];
            _asParent = [.. asParent.Select(l => l.ToArray())];

            // Only siblings with no shared parent on the tree pull on each other: children of the
            // same parents are already held together under them, and pulling half-siblings
            // together moved a first marriage's child when a second marriage's child arrived.
            _siblings = [.. Enumerable.Range(0, _nb).Select(b => blocks[b].Members
                .SelectMany(m => g.Siblings[m].Where(blockOf.ContainsKey).Select(s => (Me: m, Sib: s)))
                .Where(t => blockOf[t.Sib] != b && !g.Parents[t.Me].Intersect(g.Parents[t.Sib]).Any()).ToArray())];

            // Pairs in different layers that overlap in height. A block's line zone (see
            // PlaceComponent) is only kept clear of other families: its own children, from any
            // of its marriages, hang from it, so between parent and child only the people
            // themselves must not collide.
            var parentOf = families.SelectMany(f => f.Parents.Select(p => blockOf[p]).Distinct()
                .SelectMany(pb => f.Children.Select(ch => (pb, blockOf[ch])))).ToHashSet();
            _collide = new bool[_nb, _nb];
            for (var i = 0; i < _nb; i++)
                for (var j = i + 1; j < _nb; j++)
                {
                    if (blocks[i].Layer == blocks[j].Layer) continue;
                    var related = parentOf.Contains((i, j)) || parentOf.Contains((j, i));
                    var (bi, bj) = related ? (blocks[i].NodeBottom, blocks[j].NodeBottom) : (blocks[i].Bottom, blocks[j].Bottom);
                    _collide[i, j] = bi > blocks[j].Top && bj > blocks[i].Top;
                }
            _collidesWith = [.. Enumerable.Range(0, _nb).Select(i => Enumerable.Range(0, _nb).Where(j => j > i && _collide[i, j]).ToArray())];
        }

        private double Mean(int[] people)
        {
            double sum = 0;
            foreach (var p in people) sum += _bx[_blockOf[p]] + _off[p];
            return sum / people.Length;
        }

        // The search solves positions thousands of times, so each family's centre is worked out
        // once and kept until someone in it moves.
        private double ParentMean(int f) => double.IsNaN(_parentMean[f]) ? _parentMean[f] = Mean(_famParents[f]) : _parentMean[f];
        private double KidMean(int f) => double.IsNaN(_kidMean[f]) ? _kidMean[f] = Mean(_famKids[f]) : _kidMean[f];

        private void ForgetMeans()
        {
            Array.Fill(_parentMean, double.NaN);
            Array.Fill(_kidMean, double.NaN);
        }

        private double Target(int b)
        {
            double sum = 0, weight = 0;
            foreach (var (f, ch) in _asChild[b])
            {
                sum += ParentMean(f) - _off[ch];
                weight += 1;
            }
            foreach (var (f, share) in _asParent[b])
            {
                var kids = _famKids[f];
                sum += (_bx[b] + (KidMean(f) - ParentMean(f)) / share) * kids.Length;
                weight += kids.Length;
            }
            foreach (var (me, sib) in _siblings[b])
            {
                sum += 0.3 * (_bx[_blockOf[sib]] + _off[sib] - _off[me]);
                weight += 0.3;
            }
            return weight > 0 ? sum / weight : _bx[b];
        }

        private void Relax()
        {
            var t = new double[_nb];
            for (var it = 0; it < RelaxIterations; it++)
            {
                ForgetMeans();
                for (var b = 0; b < _nb; b++) t[b] = Target(b);
                for (var b = 0; b < _nb; b++) _bx[b] += 0.5 * (t[b] - _bx[b]);
                for (var p = 0; p < 4; p++)
                    foreach (var (l, r, d) in _cons)
                    {
                        var v = _bx[l] + d - _bx[r];
                        if (v > 0) { _bx[l] -= v / 2; _bx[r] += v / 2; }
                    }
            }
        }

        // Every constraint L→R has L before R in `order`, so one pass makes them all hold.
        // Then coordinate descent within the room the neighbours leave, until it settles.
        private void EnforceAndPolish(IEnumerable<int> order)
        {
            // "A left of C" says nothing new when some B is right of A and left of C, and there are
            // many such pairs; only the ones that matter are walked, with the same result.
            var words = (_nb + 63) / 64;
            var after = new ulong[_nb * words];
            foreach (var (l, r, _) in _cons) after[l * words + r / 64] |= 1UL << (r % 64);
            var implied = new ulong[words];
            var (preds, succs) = (new List<int>[_nb], new List<int>[_nb]);
            for (var b = 0; b < _nb; b++) (preds[b], succs[b]) = ([], []);
            for (var l = 0; l < _nb; l++)
            {
                Array.Clear(implied);
                for (var m = 0; m < _nb; m++)
                    if ((after[l * words + m / 64] >> (m % 64) & 1) != 0)
                        for (var w = 0; w < words; w++) implied[w] |= after[m * words + w];
                for (var r = 0; r < _nb; r++)
                    if (((after[l * words + r / 64] & ~implied[r / 64]) >> (r % 64) & 1) != 0) { preds[r].Add(l); succs[l].Add(r); }
            }
            foreach (var b in order)
                foreach (var l in preds[b]) _bx[b] = Math.Max(_bx[b], _bx[l] + (_width[l] + NodeSpacingX));
            ForgetMeans();
            for (var it = 0; it < PolishIterations; it++)
            {
                double moved = 0;
                for (var b = 0; b < _nb; b++)
                {
                    double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
                    foreach (var l in preds[b]) lo = Math.Max(lo, _bx[l] + (_width[l] + NodeSpacingX));
                    foreach (var r in succs[b]) hi = Math.Min(hi, _bx[r] - (_width[b] + NodeSpacingX));
                    if (lo > hi) continue;
                    var to = Math.Clamp(Target(b), lo, hi);
                    if (to == _bx[b]) continue;
                    moved = Math.Max(moved, Math.Abs(to - _bx[b]));
                    _bx[b] = to;
                    foreach (var f in _parentIn[b]) _parentMean[f] = double.NaN;
                    foreach (var f in _kidIn[b]) _kidMean[f] = double.NaN;
                }
                if (moved < 0.01) break;
            }
        }

        // A child a few units off their parents' line leaves a small kink in it that looks like a
        // mistake. Where there's room, close it by sliding one side: the child, the child with
        // everyone below, the parents, or the parents with everyone above. Kept only if it
        // leaves fewer kinks overall and breaks no spacing.
        private const double Kink = 40;

        private void Straighten()
        {
            var below = Reach(_asParent.Select(l => l.SelectMany(t => _famKids[t.F]).Select(m => _blockOf[m])));
            var above = Reach(_asChild.Select(l => l.SelectMany(t => _famParents[t.F]).Select(m => _blockOf[m])));
            for (var pass = 0; pass < 4; pass++)
            {
                var moved = false;
                for (var f = 0; f < _famKids.Length; f++)
                    foreach (var kid in _famKids[f])
                    {
                        var gap = Mean(_famParents[f]) - (_bx[_blockOf[kid]] + _off[kid]);
                        if (Math.Abs(gap) is < 0.01 or > Kink) continue;
                        var (kb, pb) = (_blockOf[kid], _blockOf[_famParents[f][0]]);
                        if (kb == pb) continue;
                        moved |= Slide([kb], gap) || Slide(below[kb], gap) || Slide([pb], -gap) || Slide(above[pb], -gap);
                    }
                if (!moved) break;
            }
        }

        private static HashSet<int>[] Reach(IEnumerable<IEnumerable<int>> next)
        {
            var to = next.Select(n => n.Distinct().ToArray()).ToArray();
            return [.. Enumerable.Range(0, to.Length).Select(b =>
            {
                var seen = new HashSet<int> { b };
                var stack = new Stack<int>([b]);
                while (stack.Count > 0)
                    foreach (var n in to[stack.Pop()])
                        if (seen.Add(n)) stack.Push(n);
                return seen;
            })];
        }

        private bool Slide(HashSet<int> set, double by)
        {
            foreach (var (l, r, d) in _cons)
            {
                var (inL, inR) = (set.Contains(l), set.Contains(r));
                if (inL != inR && _bx[l] + (inL ? by : 0) + d > _bx[r] + (inR ? by : 0) + 0.01) return false;
            }
            var before = Kinks();
            foreach (var b in set) _bx[b] += by;
            if (Kinks() < before - 0.01) return true;
            foreach (var b in set) _bx[b] -= by;
            return false;
        }

        private double Kinks()
        {
            double count = 0;
            for (var f = 0; f < _famKids.Length; f++)
            {
                var stem = Mean(_famParents[f]);
                foreach (var kid in _famKids[f])
                {
                    var gap = Math.Abs(stem - _bx[_blockOf[kid]] - _off[kid]);
                    if (gap > 0.5 && gap <= Kink) count += 1;
                }
                // Otherwise even: a family should also stay centred.
                count += Math.Abs(stem - Mean(_famKids[f])) / 400;
            }
            return count;
        }

        // Roughly where everyone would stand, starting from a drawing close to this one: a few steps of
        // the same two phases, for a fifth of the time. Overwrites the last answer it gave.
        public double[] Glance(Dictionary<int, List<int>> rows, double[] from)
        {
            for (var b = 0; b < _nb; b++)
            {
                double sum = 0;
                var members = _blocks[b].Members;
                for (var k = 0; k < members.Count; k++) { _off[members[k]] = k * SpouseSpacingX; sum += from[members[k]]; }
                _bx[b] = sum / members.Count - _width[b] / 2;
            }
            for (var it = 0; it < 4; it++)
            {
                ForgetMeans();
                for (var b = 0; b < _nb; b++) _target[b] = Target(b);
                for (var b = 0; b < _nb; b++) _bx[b] += 0.5 * (_target[b] - _bx[b]);
                foreach (var row in rows.Values) SpaceOut(row);
            }

            for (var b = 0; b < _nb; b++)
            {
                _before[b].Clear();
                _behind[b].Clear();
                (_middle[b], _byMiddle[b]) = (_bx[b] + _width[b] / 2, b);
            }
            void Apart(int l, int r) { _before[r].Add(l); _behind[l].Add(r); }
            foreach (var row in rows.Values)
                for (var k = 0; k + 1 < row.Count; k++) Apart(row[k], row[k + 1]);
            for (var i = 0; i < _nb; i++)
                foreach (var j in _collidesWith[i])
                    if (_middle[i] <= _middle[j]) Apart(i, j); else Apart(j, i);
            Array.Sort(_middle, _byMiddle);
            foreach (var b in _byMiddle)
                foreach (var l in _before[b]) _bx[b] = Math.Max(_bx[b], _bx[l] + _width[l] + NodeSpacingX);
            ForgetMeans();
            for (var it = 0; it < 10; it++)
            {
                double moved = 0;
                for (var k = 0; k < _nb; k++)
                {
                    var b = _byMiddle[it % 2 == 0 ? _nb - 1 - k : k];
                    double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
                    foreach (var l in _before[b]) lo = Math.Max(lo, _bx[l] + _width[l] + NodeSpacingX);
                    foreach (var r in _behind[b]) hi = Math.Min(hi, _bx[r] - _width[b] - NodeSpacingX);
                    if (lo > hi) continue;
                    var to = Math.Clamp(Target(b), lo, hi);
                    if (to == _bx[b]) continue;
                    moved = Math.Max(moved, Math.Abs(to - _bx[b]));
                    _bx[b] = to;
                    foreach (var f in _parentIn[b]) _parentMean[f] = double.NaN;
                    foreach (var f in _kidIn[b]) _kidMean[f] = double.NaN;
                }
                if (moved < 3) break;
            }
            for (var b = 0; b < _nb; b++)
                foreach (var m in _blocks[b].Members) _glance[m] = _bx[b] + _off[m];
            return _glance;
        }

        // Moves the blocks of one row as little as possible so that none overlaps the next: any that
        // would are put side by side around their common middle.
        private void SpaceOut(List<int> row)
        {
            var groups = 0;
            double before = 0;
            foreach (var b in row)
            {
                (_groupAt[groups], _groupSize[groups]) = (_bx[b] - before, 1);
                groups++;
                before += _width[b] + NodeSpacingX;
                for (; groups > 1 && _groupAt[groups - 2] > _groupAt[groups - 1]; groups--)
                {
                    var (one, two) = (_groupSize[groups - 2], _groupSize[groups - 1]);
                    _groupAt[groups - 2] = (_groupAt[groups - 2] * one + _groupAt[groups - 1] * two) / (one + two);
                    _groupSize[groups - 2] = one + two;
                }
            }
            before = 0;
            for (var (k, next) = (0, 0); k < groups; k++)
                for (var n = 0; n < _groupSize[k]; n++, next++)
                {
                    _bx[row[next]] = _groupAt[k] + before;
                    before += _width[row[next]] + NodeSpacingX;
                }
        }

        // Positions for everyone, for the rows and the order inside each block as they are now.
        public double[] Solve(Dictionary<int, List<int>> rows, bool straighten = false)
        {
            foreach (var bl in _blocks)
                for (var k = 0; k < bl.Members.Count; k++) _off[bl.Members[k]] = k * SpouseSpacingX;
            _cons.Clear();
            foreach (var row in rows.Values)
            {
                double cur = 0;
                foreach (var b in row) { _bx[b] = cur; cur += _width[b] + NodeSpacingX; }
                var shift = (cur - NodeSpacingX) / 2;
                foreach (var b in row) _bx[b] -= shift;
                for (var k = 0; k + 1 < row.Count; k++) _cons.Add((row[k], row[k + 1], _width[row[k]] + NodeSpacingX));
            }

            // Phase 1: layers only, like ordinary layered drawing.
            Relax();
            EnforceAndPolish(rows.Keys.Order().SelectMany(l => rows[l]));

            // Phase 2: blocks in different layers that overlap in height must not collide either.
            var center = new double[_nb];
            for (var b = 0; b < _nb; b++) center[b] = _bx[b] + _width[b] / 2;
            for (var i = 0; i < _nb; i++)
                for (var j = i + 1; j < _nb; j++)
                {
                    if (!_collide[i, j]) continue;
                    var (l, r) = center[i] < center[j] || (center[i] == center[j] && i < j) ? (i, j) : (j, i);
                    _cons.Add((l, r, _width[l] + NodeSpacingX));
                }
            EnforceAndPolish(Enumerable.Range(0, _nb).OrderBy(b => center[b]).ThenBy(b => b));
            if (straighten) Straighten();

            var x = new double[_people];
            for (var b = 0; b < _nb; b++)
                foreach (var m in _blocks[b].Members) x[m] = _bx[b] + _off[m];
            return x;
        }
    }
}
