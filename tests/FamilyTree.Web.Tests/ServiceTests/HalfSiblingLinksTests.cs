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
}
