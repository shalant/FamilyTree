using FamilyTree.Web.Services;
using FamilyTree.Web.Tests.LayoutQuality;
using FluentAssertions;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ServiceTests;

// A family's children's bar is broken where another family's line passes through it
// (TimelineLayoutEngine, 2026-12-16).
public class FamilyBarGapTests
{
    // Bar from 0 to 400 at height 100, stem at 100, children at 0 and 400.
    private static readonly FamilyUnit Family =
        new(null, new StemLine(100, 0, 100), new SiblingSpan(0, 400, 100), [new ChildDrop(0, 160), new ChildDrop(400, 160)]);

    private static SiblingSpan Gapped(params (double, double, double, double)[] lines) =>
        TimelineLayoutEngine.GapSpans([Family], lines).Single().Span!;

    [Fact]
    public void LinePassingThroughTheBar_BreaksIt()
    {
        var span = Gapped((250, 20, 250, 200));

        span.Segments.Should().Equal((0, 100, 245, 100), (255, 100, 400, 100));
    }

    [Theory]
    [InlineData(250, 20, 100)]   // ends on the bar: joins it, doesn't pass through
    [InlineData(250, 130, 200)]  // wholly below it
    [InlineData(105, 20, 200)]   // beside this family's own stem
    [InlineData(395, 20, 200)]   // beside this family's own drop, at the bar's end
    public void OtherLines_LeaveTheBarWhole(double x, double top, double bottom) =>
        Gapped((x, top, x, bottom)).Gaps.Should().BeNull();

    [Fact]
    public void TwoLinesCloserThanAGap_ShareOne() =>
        Gapped((250, 20, 250, 200), (256, 20, 256, 200)).Gaps.Should().Equal(250);

    [Fact]
    public void AGap_DoesNotHideTheCrossingFromTheScore()
    {
        var families = TimelineLayoutEngine.GapSpans([Family], [(250, 20, 250, 200)]);
        var layout = new FamilyTreeLayout([], [], [.. families, new FamilyUnit(null, new StemLine(250, 20, 200), null, [])], [], [], 500, 300, 0);

        LayoutQualityMetrics.Compute(layout, [], []).Crossings.Should().Be(1);
    }

    // Holds on every checked-in family: no other family's upright runs through an unbroken bar.
    [Fact]
    public void NoFixture_HasALineRunningThroughAnUnbrokenBar()
    {
        var through = new List<string>();
        foreach (var fixture in LayoutFixture.LoadAll())
        {
            var layout = fixture.Layout(new TimelineLayoutEngine()).Layout;
            var uprights = LayoutQualityMetrics.Segments(layout).Where(s => Math.Abs(s.X1 - s.X2) < 0.5).ToList();
            for (var f = 0; f < layout.Connectors.Count; f++)
            {
                var family = layout.Connectors[f];
                if (family.Span is not { } bar) continue;
                var own = family.Drops.Select(d => d.CenterX).Append(family.Stem.X).ToList();
                // Each piece as drawn, so a bar with a gap where the line passes is fine.
                foreach (var (x1, y, x2, _) in bar.Segments)
                    through.AddRange(uprights
                        .Where(u => u.Owner != f && u.X1 > x1 + SiblingLink.JumpGap && u.X1 < x2 - SiblingLink.JumpGap
                            && Math.Min(u.Y1, u.Y2) < y - 0.5 && Math.Max(u.Y1, u.Y2) > y + 0.5
                            && own.All(x => Math.Abs(x - u.X1) > SiblingLink.JumpGap))
                        .Select(u => $"{fixture.Name}: x={u.X1:0} through the bar at y={y:0}"));
            }
        }

        through.Should().BeEmpty();
    }
}
