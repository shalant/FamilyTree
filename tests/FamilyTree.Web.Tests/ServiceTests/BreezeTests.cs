using Bunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ServiceTests;

// The light breeze: one generation at a time, left to right, once per 20-second cycle.
public class BreezeTests
{
    private static LayoutNode Node(int x, int depth) =>
        new(new PersonDto { Id = Guid.NewGuid(), FirstName = "P", LastName = "Q" }, x, depth * 100, depth, false, 60);

    [Fact]
    public void WithinAGeneration_TheWaveGoesLeftToRight_InFourSeconds()
    {
        var left = Node(100, 0);
        var middle = Node(400, 0);
        var right = Node(700, 0);

        var d = Breeze.Delays([middle, right, left]);

        d[left.Person.Id].Should().Be(0);
        Breeze.SweepSeconds.Should().Be(4.0);
        d[middle.Person.Id].Should().BeApproximately(Breeze.SweepSeconds / 2, 0.01);
        d[right.Person.Id].Should().BeApproximately(Breeze.SweepSeconds, 0.01);
    }

    [Fact]
    public void EveryGeneration_StartsItsOwnSweepAtZero_SoOnlyOneRowIsEverMidTurn()
    {
        // The JS timer starts one generation per cycle, so each row's delays are relative to its own
        // start: leftmost 0, rightmost the sweep. A row's wave (sweep plus the 3s sway) ends well
        // inside the 20-second cycle, so two rows are never swaying at once, however many there are.
        var d = Breeze.Delays(Enumerable.Range(0, 12).SelectMany(depth => new[] { Node(0, depth), Node(300, depth), Node(900, depth) }).ToList());

        d.Values.Min().Should().Be(0);
        d.Values.Max().Should().Be(Breeze.SweepSeconds);
        (Breeze.SweepSeconds + 3.0).Should().BeLessThan(Breeze.CycleSeconds);
    }

    [Fact]
    public void PersonNode_CarriesItsBreezeDelayAndItsOwnTint_ForTheCss()
    {
        using var ctx = new Bunit.TestContext();
        var id = Guid.NewGuid();
        var cut = ctx.RenderComponent<FamilyTree.Web.Modules.Components.PersonNode>(c => c
            .Add(x => x.Person, new PersonDto { Id = id, FirstName = "P", LastName = "Q" })
            .Add(x => x.Left, 0).Add(x => x.Top, 0).Add(x => x.Size, 60)
            .Add(x => x.RelativeDepth, 1).Add(x => x.IsFocus, false).Add(x => x.BreezeDelay, 7.25));

        var style = cut.Find(".person-node").GetAttribute("style")!;
        style.Should().Contain("--b:7.25s");
        style.Should().Contain($"--tint:var(--ft-leaf-tint-{FamilyTree.Web.Modules.Components.PersonNode.LeafColorIndex(id)})");
    }

    [Fact]
    public void EachLeafSwaysItsOwnAmount_FixedById_SoARowIsNotInLockstep()
    {
        var swings = Enumerable.Range(0, 300).Select(_ => FamilyTree.Web.Modules.Components.PersonNode.LeafSway(Guid.NewGuid())).ToList();

        swings.Should().OnlyContain(s => s >= 0.7 && s <= 1.3);
        swings.Distinct().Count().Should().BeGreaterThan(50);

        var id = Guid.NewGuid();
        FamilyTree.Web.Modules.Components.PersonNode.LeafSway(id).Should().Be(FamilyTree.Web.Modules.Components.PersonNode.LeafSway(id));

        using var ctx = new Bunit.TestContext();
        var cut = ctx.RenderComponent<FamilyTree.Web.Modules.Components.PersonNode>(c => c
            .Add(x => x.Person, new PersonDto { Id = id, FirstName = "P", LastName = "Q" })
            .Add(x => x.Left, 0).Add(x => x.Top, 0).Add(x => x.Size, 60)
            .Add(x => x.RelativeDepth, 1).Add(x => x.IsFocus, false));
        cut.Find(".person-node").GetAttribute("style")!.Should().Contain(
            "--amp:" + FamilyTree.Web.Modules.Components.PersonNode.LeafSway(id).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void OneGeneration_OrOnePerson_OrNobody_IsHandled()
    {
        var only = Node(300, 4);
        Breeze.Delays([only])[only.Person.Id].Should().Be(0);
        Breeze.Delays([]).Should().BeEmpty();
    }
}
