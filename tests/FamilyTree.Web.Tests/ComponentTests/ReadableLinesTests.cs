using Bunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ComponentTests;

// 2026-12-28: where three large families meet at one couple a crossing can't be avoided, so it is made
// easy to read instead (hops, fainter old lines, the tapped person's family lit).
public class ReadableLinesTests : ComponentTestBase
{
    private static LayoutNode Node(int x, int y, string name = "P") =>
        new(new PersonDto { Id = Guid.NewGuid(), FirstName = name, LastName = "Test" }, x, y, 0, false, 60);

    private static FamilyUnit Family(double stemX, double top, double bar, params (double X, double Bottom)[] kids) => new(
        null, new StemLine(stemX, top, bar),
        new SiblingSpan(kids.Min(k => k.X), kids.Max(k => k.X), bar), [.. kids.Select(k => new ChildDrop(k.X, k.Bottom))]);

    private static FamilyTreeLayout Layout(List<LayoutNode> nodes, params FamilyUnit[] families) =>
        new(nodes, [], [.. families], [], [], 3000, 3000, 0) { SoftCorners = true };

    [Fact]
    public void ABar_HopsOverAnotherFamilysLine_AndNotOverItsOwn()
    {
        var across = Family(100, 0, 200, (100, 300), (400, 300), (800, 300));
        var down = Family(600, 100, 250, (600, 300), (700, 300));
        var hops = LineCrossings.Compute(Layout([Node(0, 0)], across, down));

        hops[0].Bar.Should().Equal(600); // the other stem, not its own children at 400
        hops[1].Bar.Should().BeEmpty();
        ConnectorPaths.Family(across, 0, hops[0].Bar).Should().Contain("L 593 200 A 7 7 0 0 1 607 200 L 790 200");
    }

    [Fact]
    public void ALineThatOnlyTouchesABar_IsNotACrossing()
    {
        var across = Family(100, 0, 200, (100, 300), (800, 300));
        var below = Family(600, 200, 250, (600, 300), (700, 300));
        LineCrossings.Compute(Layout([Node(0, 0)], across, below))[0].Bar.Should().BeEmpty();
    }

    [Fact]
    public void CrossingsCloseTogether_ShareOneHop()
    {
        var across = Family(100, 0, 200, (100, 300), (800, 300));
        ConnectorPaths.Family(across, 0, [600, 608]).Should().Contain("L 593 200 A 11 7 0 0 1 615 200");
    }

    [Theory]
    [InlineData(true, "A 7 7 0 0 1 107 50")]
    [InlineData(false, "A 7 7 0 0 0 93 50")] // drawn right to left, the hop still goes up
    public void ACoupleLine_HopsUpwards_WhicheverWayItIsDrawn(bool leftToRight, string hop)
    {
        var arc = leftToRight ? new CoupleArc(0, 50, 200, 50, 50, 100, 50) : new CoupleArc(200, 50, 0, 50, 50, 100, 50);
        ConnectorPaths.Couple(arc, 0, [(100, 50)]).Should().Contain(hop);
    }

    [Theory]
    [InlineData(1000, 300, true)]
    [InlineData(300, 300, false)]   // short
    [InlineData(1000, 1100, false)] // long, but the youngest generations
    public void OnlyLongLinesFarBack_AreFaint(double right, double childY, bool faint)
    {
        var family = Family(0, 0, childY - 50, (0, childY), (right, childY));
        LineCrossings.IsFaint(family, Layout([Node(0, 0), Node(0, 1200)], family)).Should().Be(faint);
    }

    // Grandpa + Grandma have Mum and Aunt; Mum + Dad have Kid; Aunt + Uncle have Cousin.
    private static Dictionary<string, PersonDto> People()
    {
        PersonDto P(string name, int year, params PersonDto[] parents) => new()
        {
            Id = Guid.NewGuid(), FirstName = name, LastName = "Test", BirthDate = new DateOnly(year, 1, 1), ParentIds = [.. parents.Select(p => p.Id)],
        };
        var (grandpa, grandma) = (P("Grandpa", 1920), P("Grandma", 1922));
        var (mum, aunt) = (P("Mum", 1950, grandpa, grandma), P("Aunt", 1952, grandpa, grandma));
        var (dad, uncle) = (P("Dad", 1949), P("Uncle", 1951));
        List<PersonDto> all = [grandpa, grandma, mum, aunt, dad, uncle, P("Kid", 1980, mum, dad), P("Cousin", 1982, aunt, uncle)];
        foreach (var p in all) p.ChildIds = [.. all.Where(c => c.ParentIds.Contains(p.Id)).Select(c => c.Id)];
        foreach (var (a, b) in new[] { (grandpa, grandma), (mum, dad), (aunt, uncle) }) { a.SpouseIds = [b.Id]; b.SpouseIds = [a.Id]; }
        return all.ToDictionary(p => p.FirstName);
    }

    [Theory]
    [InlineData("Mum", 2, "Mum,Dad,Kid,Grandpa,Grandma,Aunt")]
    [InlineData("Kid", 1, "Kid,Mum,Dad")]
    [InlineData("Uncle", 1, "Uncle,Aunt,Cousin")]
    public void Light_IsTheCloseFamily_UnderBothEngines(string who, int lines, string expected)
    {
        var people = People();
        List<PersonDto> all = [.. people.Values];
        foreach (IFamilyTreeLayoutEngine engine in new IFamilyTreeLayoutEngine[] { new TimelineLayoutEngine(), new FamilyTreeLayoutEngine() })
        {
            var light = FamilyLight.For(engine.ComputeLayout(all, CoupleHelper.Derive(all), people["Kid"].Id), people[who].Id)!;
            all.Where(p => light.People.Contains(p.Id)).Select(p => p.FirstName).Should().BeEquivalentTo(expected.Split(','));
            light.Connectors.Should().HaveCount(lines);
        }
    }

    // One family's bar at y 200 runs over the stem of another at x 600.
    private static FamilyTreeLayout Crossed()
    {
        LayoutNode N(string first, string last, int x, int y, params LayoutNode[] parents) => new(new PersonDto
        {
            Id = Guid.NewGuid(), FirstName = first, LastName = last, ParentIds = [.. parents.Select(p => p.Person.Id)],
        }, x, y, 0, false, 60);
        var (ann, bob, cat) = (N("Ann", "Oak", 0, 0), N("Bob", "Oak", 200, 0), N("Cat", "Elm", 600, 70));
        List<LayoutNode> nodes = [ann, bob, cat, N("Dan", "Oak", 100, 330, ann, bob), N("Eve", "Oak", 800, 330, ann, bob), N("Fay", "Elm", 600, 330, cat)];
        return Layout(nodes, Family(100, 0, 200, (100, 300), (800, 300)), Family(600, 100, 250, (600, 300)));
    }

    [Fact]
    public void ACrossing_SaysWhoseLinesTheyAre()
    {
        var note = LineCrossings.Notes(Crossed()).Should().ContainSingle().Subject;
        (note.X, note.Y).Should().Be((600d, 200d));
        note.Across.Should().Be("Ann & Bob Oak and their children");
        note.Down.Should().Equal("Cat Elm and their child");
    }

    [Fact]
    public void CrossingASiblingLink_NamesTheSiblings()
    {
        var layout = Crossed();
        var (dan, eve) = (layout.Nodes[3], layout.Nodes[4]);
        var note = LineCrossings.Notes(layout with { SiblingLinks = [new(dan.X, dan.Y, eve.X, eve.Y, 100)] });
        note.Should().ContainSingle("a sibling link that ends on its own person crosses nobody there")
            .Which.Down.Should().Equal("Cat Elm and their child");

        var link = new SiblingLink(300, 330, 1000, 330, 100);
        LineCrossings.Notes(layout with
        {
            Nodes = [.. layout.Nodes, Node(300, 330, "Gus"), Node(1000, 330, "Hal")], SiblingLinks = [link],
        }).Should().Contain(n => n.X == 300 && n.Down.Single() == "Gus & Hal Test (siblings)");
    }

    private sealed class Fixed(FamilyTreeLayout layout) : IFamilyTreeLayoutEngine
    {
        public FamilyTreeLayout ComputeLayout(List<PersonDto> people, List<FamilyTree.Shared.DTOs.CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId = null) => layout;
    }

    [Fact]
    public void Canvas_ExplainsACrossing_OnHoverOrTap_UntilTheTreeIsPressed()
    {
        JSInterop.SetupModule("/js/canvas-interaction.js?v=2").SetupVoid("init", _ => true);
        var layout = Crossed();
        Services.AddSingleton<IFamilyTreeLayoutEngine>(new Fixed(layout));
        var background = 0;
        var cut = RenderComponent<FamilyTreeCanvas>(p => p.Add(x => x.People, [.. layout.Nodes.Select(n => n.Person)])
            .Add(x => x.OnBackgroundTapped, () => background++));

        cut.FindAll(".ft-crossing-tip").Should().BeEmpty();
        cut.Find(".ft-crossing").TriggerEvent("onmouseenter", new MouseEventArgs { ClientX = 500, ClientY = 400 });
        cut.Find(".ft-crossing-tip").TextContent.Should().Contain("cross but don't join").And.Contain("Ann & Bob Oak").And.Contain("Cat Elm");
        cut.Find(".ft-crossing").TriggerEvent("onmouseleave", new MouseEventArgs());
        cut.FindAll(".ft-crossing-tip").Should().BeEmpty();

        cut.Find(".ft-crossing").Click();
        cut.FindAll(".ft-crossing-tip").Should().HaveCount(1);
        cut.Find(".ft-crossing").TriggerEvent("onmouseleave", new MouseEventArgs());
        cut.FindAll(".ft-crossing-tip").Should().HaveCount(1, "a tapped note stays");
        background.Should().Be(0, "a tap on a crossing is not a tap on the tree");
        cut.Find("#ft-viewport").PointerDown();
        cut.FindAll(".ft-crossing-tip").Should().BeEmpty();
    }

    [Fact]
    public void Canvas_FadesOthersOnlyWhileAsked_AndKeepsTheLinesLit()
    {
        JSInterop.SetupModule("/js/canvas-interaction.js?v=2").SetupVoid("init", _ => true);
        var people = People();
        List<PersonDto> all = [.. people.Values];
        var background = 0;
        var cut = RenderComponent<FamilyTreeCanvas>(p => p.Add(x => x.People, all).Add(x => x.Couples, CoupleHelper.Derive(all))
            .Add(x => x.FocusId, people["Kid"].Id).Add(x => x.LitPersonId, people["Kid"].Id).Add(x => x.FadeOthers, true)
            .Add(x => x.OnBackgroundTapped, () => background++));

        cut.FindAll("g.ft-line-lit").Should().HaveCount(1);
        cut.FindAll(".person-node.ft-offpath").Should().HaveCount(5);

        cut.SetParametersAndRender(p => p.Add(x => x.FadeOthers, false));
        cut.FindAll("g.ft-line-lit").Should().HaveCount(1);
        cut.FindAll(".person-node.ft-offpath").Should().BeEmpty();

        cut.Find(".person-node").Click();
        background.Should().Be(0, "a tap on a person is not a tap on the tree");
        cut.Find("#ft-viewport").Click();
        background.Should().Be(1);
    }
}
