using FamilyTree.Web.Services;
using FamilyTree.Web.Tests.LayoutQuality;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

// The offer of a better layout says what is better about it (2026-12-28).
public class LayoutOfferTests
{
    [Theory]
    [InlineData(3, 150, 2, 100, "It has 1 fewer crossed line, and children closer to their parents.")]
    [InlineData(3, 150, 1, 149, "It has 2 fewer crossed lines.")]
    [InlineData(3, 150, 3, 100, "It has children closer to their parents. The number of crossed lines hasn't gone down.")]
    [InlineData(3, 150, 3, 150, "It is a little tidier overall.")]
    public void Describe_NamesOnlyWhatImproved(int tangles, double far, int tanglesAfter, double farAfter, string expected) =>
        LayoutOffer.Describe((tangles, far), (tanglesAfter, farAfter)).Should().Be(expected);

    [Fact]
    public void Describe_OfTheSameDrawing_ClaimsNoImprovement()
    {
        var best = new BestTimelineLayoutEngine();
        var (shown, people, couples) = LayoutFixture.LoadNamed("realistic-two-families").Layout(best);
        var places = shown.Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X);

        LayoutOffer.Describe(best, people, couples, places).Should().Be("It is a little tidier overall.");
    }

    // The engine remembers arrangements for everyone. Measuring one that is only offered must not
    // become the drawing of somebody who hasn't said yes.
    [Fact]
    public void MeasuringAnOfferedDrawing_LeavesTheTreePeopleSeeAlone()
    {
        var engine = new TimelineLayoutEngine();
        var (_, people, couples) = LayoutFixture.LoadNamed("realistic-two-families").Layout(new BestTimelineLayoutEngine());
        foreach (var p in people) p.BirthDate = p.BirthDate?.AddYears(1); // a tree no other test has drawn
        var poor = people.OrderBy(p => p.FirstName).Select((p, i) => (p.Id, X: (double)i)).ToDictionary(t => t.Id, t => t.X);

        engine.Faults(people, couples, poor).Tangles.Should().BeGreaterThan(0);
        var first = engine.ComputeLayout(people, couples, null);
        var again = engine.Faults(people, couples, poor);

        again.Tangles.Should().BeGreaterThan(0);
        LayoutQualityMetrics.Compute(first, people, couples).Crossings.Should().BeLessThan(again.Tangles);
    }
}
