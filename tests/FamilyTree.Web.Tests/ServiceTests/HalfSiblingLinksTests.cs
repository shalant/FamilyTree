using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ServiceTests;

// Half-brothers hang from different couples, so nothing on screen said they were siblings
// (asked 2026-12-20). A light dotted link joins neighbours; far-apart ones keep the focus bracket.
public class HalfSiblingLinksTests
{
    private static PersonDto P(string name, params PersonDto[] parents) =>
        new() { Id = Guid.NewGuid(), FirstName = name, LastName = "Test", ParentIds = parents.Select(p => p.Id).ToList() };

    private static LayoutNode At(PersonDto p, int x, int y) => new(p, x, y, 0, false, 60);

    private readonly PersonDto _dad = P("Dad"), _first = P("First"), _second = P("Second");

    [Fact]
    public void HalfBrothers_NextToEachOther_AreLinked_ButFullBrothersAreNot()
    {
        var ray = P("Ray", _dad, _first);
        var morton = P("Morton", _dad, _second); var william = P("William", _dad, _second);

        var links = HalfSiblingLinks.Compute([At(ray, 100, 100), At(morton, 260, 140), At(william, 420, 150)]);

        // Ray to Morton only: Morton and William already share one connector.
        links.Should().ContainSingle().Which.Should().Match<HalfSiblingLinks.Link>(l =>
            (l.A == ray.Id && l.B == morton.Id) || (l.A == morton.Id && l.B == ray.Id));
    }

    [Fact]
    public void TheLineStopsAtTheCircleEdges_NotTheirCentres()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second);

        var l = HalfSiblingLinks.Compute([At(ray, 100, 100), At(morton, 260, 100)]).Single();

        l.X1.Should().BeApproximately(133, 0.01); // 100 + radius 30 + gap 3
        l.X2.Should().BeApproximately(227, 0.01);
        l.Y1.Should().Be(100);
    }

    [Fact]
    public void HalfBrothersFarApart_AreLeftToTheFocusBracket()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second);

        HalfSiblingLinks.Compute([At(ray, 100, 100), At(morton, 100 + (int)HalfSiblingLinks.MaxDistanceX + 1, 100)])
            .Should().BeEmpty();
    }

    [Fact]
    public void ALineThroughSomeoneElse_IsNotDrawn()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second); var between = P("Between");

        HalfSiblingLinks.Compute([At(ray, 100, 100), At(between, 180, 100), At(morton, 260, 100)])
            .Should().BeEmpty();
    }

    [Fact]
    public void FullSiblings_AreNotLinked()
    {
        var a = P("A", _dad, _first); var b = P("B", _dad, _first);

        HalfSiblingLinks.Compute([At(a, 100, 100), At(b, 260, 100)]).Should().BeEmpty();
    }

    [Fact]
    public void ThreeHalfSiblings_FormAChain_WithoutDuplicates()
    {
        var third = P("Third");
        var a = P("A", _dad, _first); var b = P("B", _dad, _second); var c = P("C", _dad, third);

        HalfSiblingLinks.Compute([At(a, 100, 100), At(b, 250, 100), At(c, 400, 100)]).Should().HaveCount(2);
    }

    // Asked 2026-12-20: the link runs along Ray's own connector bar to the line from his
    // father's other marriage, not diagonally between the circles.
    [Fact]
    public void LinkRunsAlongOneBrothersBar_ToTheOtherFamilysStem()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second);
        var rayNode = At(ray, 300, 300); var mortonNode = At(morton, 500, 340);
        FamilyUnit[] units =
        [
            new(null, new StemLine(100, 100, 280), new SiblingSpan(100, 300, 280), [new ChildDrop(300, 270)]),
            new(null, new StemLine(420, 100, 310), new SiblingSpan(420, 500, 310), [new ChildDrop(500, 310)]),
        ];

        var l = HalfSiblingLinks.Compute([rayNode, mortonNode], units).Single();

        (l.Y1, l.Y2).Should().Be((280.0, 280.0)); // Ray's bar height
        (l.X1, l.X2).Should().Be((300.0, 420.0)); // Ray's drop to the other family's stem
    }

    // The numbers from the live tree (screenshot 2026-12-20): Ray's drop at x 322 on a bar at y 190, the
    // line from Louis and Libby's marriage at x 423 running down to Morton and William's bar at y 210.
    [Fact]
    public void LiveRay_LinkIsA100pxHorizontal_AtRaysBar_ToTheLouisAndLibbyLine()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second); var william = P("William", _dad, _second);
        FamilyUnit[] units =
        [
            new(null, new StemLine(85, 95, 190), new SiblingSpan(85, 322, 190), [new ChildDrop(322, 222)]),
            new(null, new StemLine(423, 95, 210), new SiblingSpan(423, 727, 210), [new ChildDrop(525, 244), new ChildDrop(727, 244)]),
        ];

        var links = HalfSiblingLinks.Compute(
            [At(ray, 322, 252), At(morton, 525, 274), At(william, 727, 274)], units);

        var l = links.Should().ContainSingle().Subject;
        (l.X1, l.Y1, l.X2, l.Y2).Should().Be((322.0, 190.0, 423.0, 190.0));
    }

    [Fact]
    public void WhenTheOtherStemDoesNotReachTheBar_TheLineFallsBackToTheCircles()
    {
        var ray = P("Ray", _dad, _first); var morton = P("Morton", _dad, _second);
        FamilyUnit[] units =
        [
            new(null, new StemLine(100, 100, 120), new SiblingSpan(100, 300, 280), [new ChildDrop(300, 270)]),
            new(null, new StemLine(420, 100, 150), new SiblingSpan(420, 500, 150), [new ChildDrop(500, 310)]),
        ];

        var l = HalfSiblingLinks.Compute([At(ray, 300, 300), At(morton, 500, 340)], units).Single();

        l.Y1.Should().NotBe(l.Y2); // diagonal, circle to circle
    }
}
