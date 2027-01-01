using System.Diagnostics;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace FamilyTree.Web.Tests.LayoutQuality;

// The hourglass prototype, seen by every person in every fixture (2026-12-30).
public class HourglassLayoutTests(ITestOutputHelper log)
{
    public static TheoryData<bool> Heights => [false, true];

    [Theory, MemberData(nameof(Heights))]
    public void EveryoneClose_IsDrawnOnce_AndNobodyOnTopOfAnother(bool rows)
    {
        var bad = new List<string>();
        foreach (var fixture in LayoutFixture.LoadAll().Where(f => f.People is { Count: > 0 }))
        {
            var people = fixture.MapPeople();
            var couples = CoupleHelper.Derive(people);
            var (crossed, faults, most, took) = (new List<(int N, string Who)>(), 0, 0, Stopwatch.StartNew());
            foreach (var viewer in people)
            {
                var shown = CloseFamily.Of(people, viewer.Id);
                var layout = new HourglassLayoutEngine(rows).ComputeLayout(people, couples, viewer.Id, viewer.Id);
                layout.Nodes.Select(n => n.Person.Id).Should().BeEquivalentTo(shown);
                CloseFamily.Behind(people, shown).Values.Sum().Should().BeLessThanOrEqualTo(people.Count - shown.Count);

                var report = LayoutQualityMetrics.Compute(layout, [.. people.Where(p => shown.Contains(p.Id))],
                    [.. couples.Where(c => shown.Contains(c.PersonAId) && shown.Contains(c.PersonBId))]);
                if (report.NodeOverlaps > 0) bad.Add($"{fixture.Name}, {viewer.FirstName}: {report.NodeOverlaps} on top of each other");
                if (report.Crossings > 0) crossed.Add((report.Crossings, viewer.FirstName));
                faults += report.LinesThroughNodes + report.LinesThroughLabels;
                most = Math.Max(most, shown.Count);
            }
            log.WriteLine($"{fixture.Name}: {people.Count} people, most shown {most}, {people.Count - crossed.Count} views without a crossing, {faults} lines through people or names, " +
                $"{took.ElapsedMilliseconds / people.Count} ms each. Worst: {string.Join(", ", crossed.OrderByDescending(c => c.N).Take(6).Select(c => $"{c.Who} {c.N}"))}");
        }
        bad.Should().BeEmpty();
    }

    // The two ways of reaching someone hidden: the line to them, and pressing "+N" towards them after having
    // pressed every other one first. Neither may pile people up, and the tangle has to stay small.
    [Theory, InlineData(true), InlineData(false)]
    public void ReachingSomeoneHidden_DrawsNobodyOnTopOfAnother(bool byLine)
    {
        var engine = new HourglassLayoutEngine(rows: true);
        foreach (var fixture in LayoutFixture.LoadAll().Where(f => f.People is { Count: > 0 }))
        {
            var people = fixture.MapPeople();
            var couples = CoupleHelper.Derive(people);
            var (views, clean, worst) = (0, 0, 0);
            foreach (var viewer in people.Where((_, k) => k % Math.Max(1, people.Count / 4) == 0).Select(p => p.Id))
            {
                void Check(HourglassLayoutEngine.Drawing drawing, string how)
                {
                    var ids = drawing.Layout.Nodes.Select(n => n.Person.Id).ToHashSet();
                    var report = LayoutQualityMetrics.Compute(drawing.Layout, [.. people.Where(p => ids.Contains(p.Id))],
                        [.. couples.Where(c => ids.Contains(c.PersonAId) && ids.Contains(c.PersonBId))]);
                    report.NodeOverlaps.Should().Be(0, "{0}, {1}", fixture.Name, how);
                    (views, clean, worst) = (views + 1, clean + (report.Crossings == 0 ? 1 : 0), Math.Max(worst, report.Crossings));
                }
                var close = CloseFamily.Of(people, viewer);
                if (byLine)
                {
                    foreach (var target in people.Where(p => !close.Contains(p.Id)).Where((_, k) => k % 3 == 0))
                    {
                        var line = Kinship.Find(people, viewer, target.Id)?.Path ?? [];
                        if (line.Count == 0) continue;
                        var drawing = engine.Draw(people, couples, viewer, viewer, [], line);
                        drawing.Layout.Nodes.Select(n => n.Person.Id).Should().Contain(line);
                        Check(drawing, $"line to {target.FirstName}");
                    }
                    continue;
                }
                List<Guid> opened = [];
                var tried = new HashSet<Guid>();
                for (var press = 0; press < 12; press++)
                {
                    var drawing = engine.Draw(people, couples, viewer, viewer, opened, []);
                    Check(drawing, $"after {press} presses");
                    if (drawing.Behind.Keys.OrderBy(k => people.FindIndex(p => p.Id == k)).FirstOrDefault(tried.Add) is var next && next == default) break;
                    opened = CloseFamily.Open(people, viewer, opened, next);
                    opened.Should().Contain(next);
                }
            }
            log.WriteLine($"{fixture.Name}: {views} views, {clean} without a crossing, worst {worst}");
        }
    }

    // Press every "+N" until none is left: everyone related is reached, and still nobody is on top of anybody.
    [Fact]
    public void OpeningEverything_ShowsEveryoneRelated()
    {
        foreach (var fixture in LayoutFixture.LoadAll().Where(f => f.People is { Count: > 0 }))
        {
            var people = fixture.MapPeople();
            var couples = CoupleHelper.Derive(people);
            var me = people[^1].Id;
            var opened = new List<Guid>();
            var engine = new HourglassLayoutEngine(rows: true);
            var drawing = engine.Draw(people, couples, me, me, opened, []);
            for (var press = 0; drawing.Behind.Count > 0; press++)
            {
                press.Should().BeLessThanOrEqualTo(people.Count, "each press must bring someone new ({0})", fixture.Name);
                opened.AddRange(drawing.Behind.Keys);
                drawing = engine.Draw(people, couples, me, me, opened, []);
            }
            var report = LayoutQualityMetrics.Compute(drawing.Layout, people, couples);
            log.WriteLine($"{fixture.Name}: {drawing.Layout.Nodes.Count} of {people.Count} shown, {report.Crossings} crossings");
            report.NodeOverlaps.Should().Be(0, fixture.Name);
        }
    }
}
