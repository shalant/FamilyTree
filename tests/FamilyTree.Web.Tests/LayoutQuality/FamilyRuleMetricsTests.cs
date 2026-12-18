using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FamilyTree.Web.Tests.ServiceTests;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.LayoutQuality;

// The scoring itself, on hand-built layouts with a known answer, so a rule that silently
// miscounts can't pass as a baseline (same approach as LayoutQualityMetricsTests).
public class FamilyRuleMetricsTests(ITestOutputHelper output)
{
    private static PersonDto P(string name, params PersonDto[] parents) => new()
    {
        Id = Guid.NewGuid(), FirstName = name, LastName = "Test", ParentIds = parents.Select(p => p.Id).ToList(),
    };

    private static FamilyTreeLayout Layout(params (PersonDto Person, int X, int Y)[] at) =>
        new(at.Select(a => new LayoutNode(a.Person, a.X, a.Y, 0, false, 60)).ToList(), [], [], [], [], 1000, 1000, 0);

    [Fact]
    public void AStrangerBetweenSiblings_IsCounted_AndAnAdjacentPairIsNot()
    {
        var mum = P("Mum"); var dad = P("Dad");
        var a = P("Sarah", mum, dad); var b = P("Ellen", mum, dad); var stranger = P("Ida");

        var apart = FamilyRuleMetrics.Compute(Layout((mum, 100, 0), (dad, 300, 0), (a, 0, 200), (stranger, 150, 200), (b, 300, 200)),
            [mum, dad, a, b, stranger]);
        var together = FamilyRuleMetrics.Compute(Layout((mum, 100, 0), (dad, 300, 0), (a, 0, 200), (b, 120, 200), (stranger, 300, 200)),
            [mum, dad, a, b, stranger]);

        apart.StrangersBetweenSiblings.Should().Equal("Ida between Sarah, Ellen");
        together.StrangersBetweenSiblings.Should().BeEmpty();
    }

    [Fact]
    public void AStrangerOnAnotherRow_IsNotBetween()
    {
        var mum = P("Mum"); var dad = P("Dad");
        var a = P("Sarah", mum, dad); var b = P("Ellen", mum, dad); var far = P("Ancestor");

        var report = FamilyRuleMetrics.Compute(Layout((mum, 100, 0), (dad, 300, 0), (a, 0, 400), (b, 300, 400), (far, 150, 0)),
            [mum, dad, a, b, far]);

        report.StrangersBetweenSiblings.Should().BeEmpty();
    }

    [Fact]
    public void ASiblingsSpouseBetweenSiblings_IsCountedSeparatelyFromAStranger()
    {
        var mum = P("Mum"); var dad = P("Dad");
        var eliza = P("Eliza", mum, dad); var jillian = P("Jillian", mum, dad);
        var michael = P("Michael");
        jillian.SpouseIds = [michael.Id];
        michael.SpouseIds = [jillian.Id];

        var report = FamilyRuleMetrics.Compute(
            Layout((mum, 100, 0), (dad, 300, 0), (eliza, 0, 200), (michael, 150, 200), (jillian, 300, 200)),
            [mum, dad, eliza, jillian, michael]);

        report.SpousesBetweenSiblings.Should().Equal("Michael between Eliza, Jillian");
        report.StrangersBetweenSiblings.Should().BeEmpty();
    }

    [Fact]
    public void HalfSiblings_AreMeasuredByDistance_AndFullSiblingsAreNot()
    {
        var louis = P("Louis"); var lillian = P("Lillian"); var libby = P("Libby");
        var ray = P("Ray", louis, lillian);
        var william = P("William", louis, libby);
        var morton = P("Morton", louis, libby);

        var report = FamilyRuleMetrics.Compute(
            Layout((louis, 0, 0), (lillian, -200, 0), (libby, 200, 0), (ray, -500, 200), (william, 100, 200), (morton, 300, 200)),
            [louis, lillian, libby, ray, william, morton]);

        // Ray to William and Ray to Morton are half-siblings; William and Morton share both parents.
        report.HalfSiblingGaps.Should().HaveCount(2);
        report.HalfSiblingGaps.Select(g => (g.A, g.B)).Should().NotContain(g => g.A == "William" && g.B == "Morton" || g.A == "Morton" && g.B == "William");
        report.WidestHalfSiblingGap.Should().Be(800);
    }

    // The same three counts summed over the 500 generated families the ratchet uses (seed
    // 20261010), so a change to an engine is judged on families nobody tuned it on.
    [Fact]
    public void GeneratedFamilies_ScoredByEveryEngine()
    {
        output.WriteLine($"{"engine",-32}{"strangers",10}{"spouses",9}{"halfSum",9}{"halfMax",9}");
        foreach (var (name, make) in LayoutGalleryTests.Engines)
        {
            var engine = make();
            int strangers = 0, spouses = 0; double halfSum = 0, halfMax = 0;
            for (var i = 0; i < 500; i++)
            {
                var gen = FamilyTreeLayoutFuzzTests.Generated(i, FamilyTreeLayoutFuzzTests.DefaultSeed);
                var layout = engine.ComputeLayout(gen.People, gen.Couples, gen.Focus, gen.Anchor);
                var r = FamilyRuleMetrics.Compute(layout, gen.People);
                strangers += r.StrangersBetweenSiblings.Count;
                spouses += r.SpousesBetweenSiblings.Count;
                halfSum += r.HalfSiblingGaps.Sum(h => h.Distance);
                halfMax = Math.Max(halfMax, r.WidestHalfSiblingGap);
            }
            output.WriteLine($"{name,-32}{strangers,10}{spouses,9}{halfSum,9:0}{halfMax,9:0}");
        }
    }

    // Scores every fixture under every engine and prints them: a baseline, not a judgement.
    // The rules can contradict each other on a real tree, so a number here is read beside the
    // picture (FAMILYTREE_LAYOUT_GALLERY=1), not on its own.
    [Fact]
    public void EveryFixture_ScoredByEveryEngine()
    {
        foreach (var fixture in LayoutFixture.LoadAll())
        {
            output.WriteLine($"== {fixture.Name} ({fixture.People.Count} people)");
            output.WriteLine($"{"engine",-32}{"strangers",10}{"spouses",9}{"halfMax",9}");
            foreach (var (name, make) in LayoutGalleryTests.Engines)
            {
                var (layout, people, _) = fixture.Layout(make());
                var r = FamilyRuleMetrics.Compute(layout, people);
                output.WriteLine($"{name,-32}{r.StrangersBetweenSiblings.Count,10}{r.SpousesBetweenSiblings.Count,9}{r.WidestHalfSiblingGap,9:0}");
                // Names only for a small family, where they can be read; the big ones print counts.
                if (fixture.People.Count > 60) continue;
                foreach (var s in r.StrangersBetweenSiblings.Take(6)) output.WriteLine($"    stranger: {s}");
                foreach (var s in r.SpousesBetweenSiblings.Take(6)) output.WriteLine($"    spouse:   {s}");
            }
        }
    }
}
