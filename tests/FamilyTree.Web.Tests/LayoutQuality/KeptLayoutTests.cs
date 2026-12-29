using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Drawings kept from the background search (2026-12-27): drawn as found, and steady when people are added.
public class KeptLayoutTests
{
    private static readonly LayoutFixture Family = LayoutFixture.LoadNamed("realistic-two-families");

    private static (List<PersonDto> People, List<CoupleDto> Couples) Without(params Guid[] left)
    {
        var (_, people, _) = Family.Layout(new TimelineLayoutEngine());
        List<Guid> Rest(IEnumerable<Guid> ids) => [.. ids.Where(id => !left.Contains(id))];
        foreach (var p in people)
            (p.ParentIds, p.ChildIds, p.SpouseIds, p.FormerSpouseIds, p.SiblingIds) =
                (Rest(p.ParentIds), Rest(p.ChildIds), Rest(p.SpouseIds), Rest(p.FormerSpouseIds), Rest(p.SiblingIds));
        people = [.. people.Where(p => !left.Contains(p.Id))];
        return (people, CoupleHelper.Derive(people));
    }

    private static Dictionary<Guid, double> Places(FamilyTreeLayout l) => l.Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X);

    private static List<Guid> LeftToRight(FamilyTreeLayout l, ICollection<Guid> of) =>
        [.. l.Nodes.Where(n => of.Contains(n.Person.Id)).OrderBy(n => n.Depth).ThenBy(n => n.X).Select(n => n.Person.Id)];

    [Fact]
    public void AKeptDrawing_IsDrawnAsItWas_WithoutSearching()
    {
        var (people, couples) = Without();
        var shown = new BestTimelineLayoutEngine().ComputeLayout(people, couples, null);
        var engine = new TimelineLayoutEngine();

        var again = engine.ComputeKept(people, couples, null, null, new("same", Places(shown)));

        Places(again).Should().BeEquivalentTo(Places(shown));
    }

    [Fact]
    public void SomeoneNew_IsFittedIn_AndEveryoneElseStaysInOrder()
    {
        var (all, _) = Without();
        // Someone with parents on the tree and no family of their own.
        foreach (var added in all.Where(p => p.ParentIds.Count > 0 && p.ChildIds.Count == 0 && p.SpouseIds.Count == 0 && p.FormerSpouseIds.Count == 0).Take(6))
        {
            var (before, beforeCouples) = Without(added.Id);
            var old = new TimelineLayoutEngine().ComputeLayout(before, beforeCouples, null);
            var (after, afterCouples) = Without();

            var now = new TimelineLayoutEngine().ComputeKept(after, afterCouples, null, null, new($"plus {added.Id}", Places(old)));

            var others = before.Select(p => p.Id).ToHashSet();
            LeftToRight(now, others).Should().Equal(LeftToRight(old, others));
            var report = LayoutQualityMetrics.Compute(now, after, afterCouples);
            report.NodeOverlaps.Should().Be(0);
            report.LinesThroughNodes.Should().Be(0);
        }
    }

    [Fact]
    public void ASearch_IsNeverWorseThanWhatIsShown_AndIsDrawnAsFound()
    {
        var (people, couples) = Without();
        // A poor drawing to start from: everyone the wrong way round but in no family's order.
        var poor = people.OrderBy(p => p.FirstName).Select((p, i) => (p.Id, X: (double)i)).ToDictionary(t => t.Id, t => t.X);

        var found = new TimelineLayoutEngine().FindBetter(people, couples, [poor], 1, 1);
        found.Score.Should().BeLessThan(found.ShownScore * TimelineLayoutEngine.MuchBetter);

        // Scored again as a kept drawing, it is the same drawing.
        var again = new TimelineLayoutEngine().FindBetter(people, couples, [found.Places], 1, 2);
        again.ShownScore.Should().BeApproximately(found.Score, 0.5);
    }

    [Fact]
    public void ASearch_GoesOnFromSeveralDrawings_AndIsTheSameEveryTime()
    {
        var (people, couples) = Without();
        var shown = Places(new BestTimelineLayoutEngine().ComputeLayout(people, couples, null));
        TimelineLayoutEngine.Found Search()
        {
            var first = new TimelineLayoutEngine().FindBetter(people, couples, [shown], 4, 1);
            first.Pool.Count.Should().BeGreaterThan(1);
            var second = new TimelineLayoutEngine().FindBetter(people, couples, first.Pool, 4, 5);
            second.Score.Should().BeLessThanOrEqualTo(first.Score);
            return second;
        }
        Search().Places.Should().Equal(Search().Places);
    }

    // The search only avoids what it counts, so what it says it found must be what is drawn.
    [Theory, InlineData("realistic-two-families"), InlineData("realistic-descendants"), InlineData("extreme"), InlineData("two-bridges")]
    public void ASearch_CountsEveryFaultThatIsDrawn(string name)
    {
        var (shownLayout, people, couples) = LayoutFixture.LoadNamed(name).Layout(new BestTimelineLayoutEngine());
        for (var seed = 1; seed <= 3; seed++)
        {
            var found = new TimelineLayoutEngine().FindBetter(people, couples, [Places(shownLayout)], 2, seed);
            var drawn = new TimelineLayoutEngine().ComputeKept(people, couples, null, null, new($"{name} {seed}", found.Places));
            var report = LayoutQualityMetrics.Compute(drawn, people, couples);
            (report.Crossings + report.LinesThroughNodes + report.LinesThroughLabels).Should().BeLessThanOrEqualTo(found.Tangles);
        }
    }

    [Theory, InlineData(1), InlineData(2)]
    public void WhatIsOffered_IsNeverMoreTangled(int seed)
    {
        var (_, people, couples) = Family.Layout(new TimelineLayoutEngine());
        var shown = new BestTimelineLayoutEngine().ComputeLayout(people, couples, null);

        var found = LayoutImprover.Search(new TimelineLayoutEngine(), people, couples, [Places(shown)], 3, seed, () => true, null);

        found.Score.Should().BeLessThanOrEqualTo(found.ShownScore);
        var now = new TimelineLayoutEngine().ComputeKept(people, couples, null, null, new($"offer {seed}", found.Places));
        int Tangles(FamilyTreeLayout l)
        {
            var r = LayoutQualityMetrics.Compute(l, people, couples);
            return r.Crossings + r.MergedLines + r.LinesThroughNodes + r.LinesThroughLabels;
        }
        Tangles(now).Should().BeLessThanOrEqualTo(Tangles(shown));
    }

    [Fact]
    public void ASearch_CanBeStopped()
    {
        var (people, couples) = Without();
        var ticks = 0;
        var search = () => new TimelineLayoutEngine().FindBetter(people, couples, [people.ToDictionary(p => p.Id, _ => 0.0)], 5, 1,
            () => { if (++ticks == 10) throw new OperationCanceledException(); });
        search.Should().Throw<OperationCanceledException>();
        ticks.Should().Be(10);
    }
}
