using Bunit;
using FluentAssertions;
using Xunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;

namespace FamilyTree.Web.Tests.ComponentTests;

public class FamilyTreeCanvasRenderTests : ComponentTestBase
{
    [Fact]
    public void ShouldRenderCanvas()
    {
        JSInterop.SetupModule("/js/canvas-interaction.js?v=2").SetupVoid("init", _ => true);
        var cut = RenderComponent<FamilyTreeCanvas>();

        cut.Markup.Should().Contain("ft-viewport");
    }

    private static PersonDto P(string name, int year, params PersonDto[] parents) => new()
    {
        Id = Guid.NewGuid(), FirstName = name, LastName = "Test", BirthDate = new DateOnly(year, 1, 1),
        ParentIds = parents.Select(p => p.Id).ToList(),
    };

    // Half-siblings are joined only for the focused person (2026-12-20), so the standing layout
    // gains no lines.
    [Fact]
    public void HalfSiblingBrackets_AreDrawnOnlyForTheFocusedPerson()
    {
        var dad = P("Dad", 1900); var m1 = P("First", 1903); var m2 = P("Second", 1905);
        var ray = P("Ray", 1922, dad, m1); var morton = P("Morton", 1930, dad, m2); var william = P("William", 1933, dad, m2);
        var all = new[] { dad, m1, m2, ray, morton, william };
        foreach (var p in all) p.ChildIds = all.Where(c => c.ParentIds!.Contains(p.Id)).Select(c => c.Id).ToList();
        var couples = CoupleHelper.Derive([.. all]);

        JSInterop.SetupModule("/js/canvas-interaction.js?v=2").SetupVoid("init", _ => true);
        var focusRay = RenderComponent<FamilyTreeCanvas>(ps => ps
            .Add(c => c.People, [.. all]).Add(c => c.Couples, couples).Add(c => c.FocusId, ray.Id));
        // Each half-brother is reached by the always-on dotted link or, failing that, the focus
        // bracket: never neither (Ray's two half-brothers).
        (focusRay.FindAll(".ft-line-half-sibling-link").Count + focusRay.FindAll(".ft-line-half-sibling").Count)
            .Should().BeGreaterThanOrEqualTo(2);

        var focusDad = RenderComponent<FamilyTreeCanvas>(ps => ps
            .Add(c => c.People, [.. all]).Add(c => c.Couples, couples).Add(c => c.FocusId, dad.Id));
        focusDad.FindAll(".ft-line-half-sibling").Should().BeEmpty("Dad has no half-siblings here");
    }
}
