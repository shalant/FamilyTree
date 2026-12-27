using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Layout v6 (2026-12-27): a relative's document joined to the live tree made 150 people, and v5
// drew lines through people and names, with strangers standing between brothers and sisters. Its
// search had run out of tries. This made-up family of the same size and shape showed the same
// faults: under v5, 5 crossings, 4 lines through names and 4 strangers between siblings.
public class LargeTreeTests
{
    [Fact]
    [Trait("Category", "Regression")]
    public void ThreeFamiliesJoinedByMarriage_AreDrawnWithoutTanglingThem()
    {
        var fixture = LayoutFixture.LoadAll().Single(f => f.Name == "large-three-families");
        var (layout, people, couples) = fixture.Layout(new TimelineLayoutEngine());
        var report = LayoutQualityMetrics.Compute(layout, people, couples);

        report.LinesThroughNodes.Should().Be(0);
        report.LinesThroughLabels.Should().BeLessThanOrEqualTo(1);
        report.Crossings.Should().BeLessThanOrEqualTo(2);
        report.NodeOverlaps.Should().Be(0);
        report.LooseCouples.Should().BeEmpty();
        FamilyRuleMetrics.Compute(layout, people).StrangersBetweenSiblings.Should().BeEmpty();
    }
}
