using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// 2026-12-30: the close-family layout on the canvas, opened a "+N" at a time.
public class CloseFamilyCanvasTests : ComponentTestBase
{
    // Grandpa's father married twice: Grandpa by First, HalfBrother by Second, who are sisters.
    // Grandma has a Brother with a Nephew. Mum is theirs; Me is Mum and Dad's.
    private static Dictionary<string, PersonDto> People()
    {
        PersonDto P(string name, int year, params PersonDto[] parents) => new()
        {
            Id = Guid.NewGuid(), FirstName = name, LastName = "Test", BirthDate = new DateOnly(year, 1, 1),
            ParentIds = [.. parents.Select(p => p.Id)],
        };
        var (great, first, second, grandmasFather) = (P("Great", 1895), P("First", 1897), P("Second", 1899), P("GrandmasFather", 1896));
        var (grandpa, half, wife) = (P("Grandpa", 1922, great, first), P("HalfBrother", 1930, great, second), P("Wife", 1931));
        var (grandma, brother) = (P("Grandma", 1923, grandmasFather), P("Brother", 1925, grandmasFather));
        var (mum, dad) = (P("Mum", 1950, grandpa, grandma), P("Dad", 1949));
        List<PersonDto> all = [great, first, second, grandmasFather, grandpa, half, wife, grandma, brother, mum, dad,
            P("Me", 1980, mum, dad), P("Kid", 1958, half, wife), P("Nephew", 1955, brother)];
        foreach (var p in all) p.ChildIds = [.. all.Where(c => c.ParentIds!.Contains(p.Id)).Select(c => c.Id)];
        foreach (var (a, b) in new[] { (great, second), (grandpa, grandma), (mum, dad), (half, wife) }) { a.SpouseIds = [b.Id]; b.SpouseIds = [a.Id]; }
        (great.FormerSpouseIds, first.FormerSpouseIds) = ([first.Id], [great.Id]);
        (first.SiblingIds, second.SiblingIds) = ([second.Id], [first.Id]);
        return all.ToDictionary(p => p.FirstName);
    }

    private sealed class MemoryFolds : ISavedFoldService
    {
        public Dictionary<(Guid, string, string), IReadOnlyList<Guid>> Saved { get; } = [];
        public IReadOnlyList<Guid>? Get(Guid personId, string layout, string treeKey) => Saved.GetValueOrDefault((personId, layout, treeKey));
        public Task SaveAsync(Guid personId, string layout, string treeKey, IReadOnlyList<Guid> heads)
        {
            Saved[(personId, layout, treeKey)] = heads;
            return Task.CompletedTask;
        }
    }

    private readonly Dictionary<string, PersonDto> _people = People();
    private readonly MemoryFolds _store = new();

    private IRenderedComponent<FamilyTreeCanvas> Show(string? focus = null)
    {
        List<PersonDto> all = [.. _people.Values];
        return RenderComponent<FamilyTreeCanvas>(p => p.Add(c => c.People, all).Add(c => c.Couples, CoupleHelper.Derive(all))
            .Add(c => c.AnchorPersonId, _people["Me"].Id).Add(c => c.FocusId, _people[focus ?? "Me"].Id));
    }

    public CloseFamilyCanvasTests()
    {
        Services.AddSingleton<ISavedFoldService>(_store);
        Services.AddSingleton<IFamilyTreeLayoutEngine>(new HourglassLayoutEngine(rows: true));
    }

    private static string[] Shown(IRenderedComponent<FamilyTreeCanvas> canvas) =>
        [.. canvas.FindComponents<PersonNode>().Select(n => n.Instance.Person.FirstName).Order()];
    private static AngleSharp.Dom.IElement Button(IRenderedComponent<FamilyTreeCanvas> canvas, string name) =>
        canvas.FindAll(".ft-fold").Single(b => b.GetAttribute("aria-label")!.Contains($"{name}'s family"));

    [Fact]
    public async Task StartsWithCloseFamily_AndOpensOneStepAtATime()
    {
        var canvas = Show();
        Shown(canvas).Should().Equal("Dad", "First", "Grandma", "GrandmasFather", "Grandpa", "Great", "Me", "Mum");
        canvas.FindAll(".ft-fold").Sum(b => int.Parse(b.TextContent)).Should().Be(6, "everyone hidden is counted once");

        await ClickAsync(Button(canvas, "Great"));
        Shown(canvas).Should().Contain(["Second", "HalfBrother"]).And.NotContain("Kid");
        await ClickAsync(Button(canvas, "HalfBrother"));
        Shown(canvas).Should().Contain(["Kid", "Wife"]).And.NotContain("Nephew");

        await ClickAsync(Button(canvas, "HalfBrother"));
        Shown(canvas).Should().Contain("HalfBrother").And.NotContain("Kid");
    }

    [Fact]
    public async Task WhatWasOpened_IsStillOpenNextTime()
    {
        await ClickAsync(Button(Show(), "Great"));
        Shown(Show()).Should().Contain("HalfBrother");
    }

    [Fact]
    public async Task FocusingOnSomeone_DrawsTheirCloseFamily_AndBackToMeLeadsHome()
    {
        var wentBack = false;
        var canvas = Show();
        await ClickAsync(Button(canvas, "Great"));
        canvas.SetParametersAndRender(p => p.Add(c => c.FocusId, _people["Nephew"].Id).Add(c => c.OnBackToMe, _ => wentBack = true));

        Shown(canvas).Should().Contain(["Nephew", "Brother", "Grandma"]).And.NotContain(["Me", "HalfBrother"]);
        await ClickAsync(Button(canvas, "Mum"));
        await ClickAsync(canvas.Find(".ft-back-to-me--elsewhere"));
        wentBack.Should().BeTrue();

        canvas.SetParametersAndRender(p => p.Add(c => c.FocusId, _people["Me"].Id));
        Shown(canvas).Should().Contain(["Me", "HalfBrother"], "what was open in the viewer's own tree still is")
            .And.NotContain("Brother", "opening someone in another person's tree isn't saved to the viewer's");
    }

    [Fact]
    public async Task OpeningAnotherBranch_FoldsTheLastOne()
    {
        var canvas = Show();
        foreach (var name in new[] { "Great", "HalfBrother" }) await ClickAsync(Button(canvas, name));
        Shown(canvas).Should().Contain("Kid");

        await ClickAsync(Button(canvas, "GrandmasFather"));
        Shown(canvas).Should().Contain("Brother").And.NotContain(["HalfBrother", "Kid"]);
        await ClickAsync(Button(canvas, "Brother"));
        Shown(canvas).Should().Contain("Nephew", "it is further along the same way");
        await ClickAsync(Button(canvas, "GrandmasFather"));
        Shown(Show()).Should().NotContain(["Brother", "Nephew"], "folding a step folds what was reached through it");
    }

    [Fact]
    public void BrothersAndSisters_StayOpenTogether()
    {
        PersonDto P(string name, params PersonDto[] parents) => new() { Id = Guid.NewGuid(), FirstName = name, LastName = "Test", ParentIds = [.. parents.Select(p => p.Id)] };
        var old = P("Old");
        var (grandpa, uncle, aunt) = (P("Grandpa", old), P("Uncle", old), P("Aunt", old));
        var mum = P("Mum", grandpa);
        var me = P("Me", mum);
        List<PersonDto> all = [old, grandpa, uncle, aunt, mum, me, P("UnclesKid", uncle), P("AuntsKid", aunt)];
        foreach (var p in all) p.ChildIds = [.. all.Where(c => c.ParentIds!.Contains(p.Id)).Select(c => c.Id)];

        List<Guid> opened = [];
        foreach (var p in new[] { grandpa, uncle, aunt }) opened = CloseFamily.Open(all, me.Id, opened, p.Id);

        opened.Should().Equal(grandpa.Id, uncle.Id, aunt.Id);
        CloseFamily.Of(all, me.Id, opened).Should().HaveCount(all.Count);
        CloseFamily.Close(all, me.Id, opened, grandpa.Id).Should().BeEmpty();
    }

    // Found in the browser 2026-12-30: the line's far end was left off screen.
    [Fact, Trait("Category", "Regression")]
    public void TheWayToSomeoneHidden_IsFramedWhole()
    {
        var module = JSInterop.SetupModule("/js/canvas-interaction.js?v=14");
        module.Mode = JSRuntimeMode.Loose;
        var canvas = Show();

        canvas.SetParametersAndRender(p => p.Add(c => c.Path,
            [.. new[] { "Me", "Mum", "Grandpa", "Great", "HalfBrother", "Kid" }.Select(n => _people[n].Id)]));

        Shown(canvas).Should().Contain(["Kid", "Second", "Wife"]).And.NotContain("Brother", "only the line and its parents are added");
        canvas.FindAll(".ft-fold").Should().BeEmpty();
        canvas.WaitForAssertion(() => module.Invocations["resetView"].Should().ContainSingle());
        module.Invocations["keepInPlace"].Should().BeEmpty();
    }

    // Two children, one with only one parent recorded: their lines crossed right under the viewer.
    [Fact, Trait("Category", "Regression")]
    public void AChildOfOneParentAlone_StandsOnThatParentsSide()
    {
        PersonDto P(string name, int year, params PersonDto[] parents) => new()
        {
            Id = Guid.NewGuid(), FirstName = name, LastName = "Test", BirthDate = new DateOnly(year, 1, 1),
            ParentIds = [.. parents.Select(p => p.Id)],
        };
        var (me, partner) = (P("Me", 1980), P("Partner", 1981));
        (me.SpouseIds, partner.SpouseIds) = ([partner.Id], [me.Id]);
        List<PersonDto> all = [me, partner, P("Both", 2010, me, partner), P("MineOnly", 2015, me)];
        foreach (var p in all) p.ChildIds = [.. all.Where(c => c.ParentIds!.Contains(p.Id)).Select(c => c.Id)];

        var layout = new HourglassLayoutEngine(rows: true).ComputeLayout(all, CoupleHelper.Derive(all), me.Id, me.Id);

        LineCrossings.Count(layout).Should().Be(0);
    }

    [Fact]
    public void EachWifeStandsByHerOwnChildren_AndTheSideOpenedFirstKeepsItsPlace()
    {
        List<PersonDto> all = [.. _people.Values];
        var me = _people["Me"].Id;
        Dictionary<string, int> At(params string[] opened) => new HourglassLayoutEngine(rows: true)
            .Draw(all, CoupleHelper.Derive(all), me, me, [.. opened.Select(n => _people[n].Id)], [])
            .Layout.Nodes.ToDictionary(n => n.Person.FirstName, n => n.X);

        var x = At("Great", "HalfBrother");
        x["Great"].Should().BeInRange(Math.Min(x["First"], x["Second"]), Math.Max(x["First"], x["Second"]));
        Math.Abs(x["HalfBrother"] - x["Second"]).Should().BeLessThan(Math.Abs(x["HalfBrother"] - x["First"]));
        Math.Abs(x["Grandpa"] - x["First"]).Should().BeLessThan(Math.Abs(x["Grandpa"] - x["Second"]));

        var both = At("Great", "HalfBrother", "Grandma", "Brother");
        both.Should().ContainKey("Nephew");
        (both["Grandpa"] < both["Grandma"]).Should().Be(x["Grandpa"] < x["Grandma"]);
    }
}
