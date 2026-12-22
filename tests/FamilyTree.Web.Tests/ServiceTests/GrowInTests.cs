using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ServiceTests;

// The once-a-day grow-in: who appears when. The animation is CSS; this is the order and the pacing.
public class GrowInTests
{
    private static LayoutNode Node(int x, int depth, bool focus = false) =>
        new(new PersonDto { Id = Guid.NewGuid(), FirstName = "P", LastName = "Q" }, x, depth * 100, depth, focus, 60);

    [Fact]
    public void FocusFirst_ThenNearestGenerationAndNearestAcross()
    {
        var focus = Node(500, 2, focus: true);
        var sibling = Node(620, 2);
        var parent = Node(500, 1);
        var grandparent = Node(460, 0);
        var farSibling = Node(900, 2);

        var d = GrowIn.Delays([grandparent, farSibling, parent, focus, sibling]);

        var order = new[] { focus, sibling, farSibling, parent, grandparent }.Select(n => d[n.Person.Id]).ToList();
        order.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        d[focus.Person.Id].Should().Be(0);
    }

    [Fact]
    public void LargeTree_LastPersonHasLanded_WithinTheFourSeconds()
    {
        var nodes = Enumerable.Range(0, 120).Select(i => Node(i * 90, i % 5, focus: i == 0)).ToList();

        var d = GrowIn.Delays(nodes);

        d.Should().HaveCount(120);
        (d.Values.Max() + GrowIn.EachSeconds).Should().BeLessThanOrEqualTo(GrowIn.TotalSeconds + 0.01);
    }

    [Fact]
    public void SmallTree_IsNotStretched_ToFillTheFourSeconds()
    {
        var d = GrowIn.Delays([Node(0, 0, focus: true), Node(100, 0), Node(200, 0)]);

        d.Values.Max().Should().BeLessThanOrEqualTo(0.30 + 0.001);
    }

    [Fact]
    public void NoPeople_NoDelays_AndOnePersonIsImmediate()
    {
        GrowIn.Delays([]).Should().BeEmpty();
        var only = Node(0, 0, focus: true);
        GrowIn.Delays([only])[only.Person.Id].Should().Be(0);
    }
}
