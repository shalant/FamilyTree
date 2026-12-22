using FamilyTree.Core.Models;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Tests.ServiceTests;

// The warning for a janky tree (2026-12-21): two people drawn on top of each other, or someone standing
// between a couple. Real layouts that pass the layout tests must stay quiet.
public class LayoutHealthTests
{
    private static LayoutNode Node(string first, int x, int y) =>
        new(new PersonDto { Id = Guid.NewGuid(), FirstName = first, LastName = "Fox" }, x, y, 0, false, 60);

    private static FamilyTreeLayout Layout(params LayoutNode[] nodes) =>
        FamilyTreeLayout.Empty with { Nodes = [.. nodes] };

    [Fact]
    public void AnOrdinaryTree_RaisesNothing()
    {
        var a = Node("Ann", 100, 100);
        var b = Node("Bob", 300, 100);
        var c = Node("Cy", 200, 300);
        var couple = new CoupleDto { PersonAId = a.Person.Id, PersonBId = b.Person.Id };

        LayoutHealth.Check(Layout(a, b, c), [couple]).Should().BeEmpty();
    }

    [Fact]
    public void TwoPeopleOnTopOfEachOther_AreAnOverlap()
    {
        var faults = LayoutHealth.Check(Layout(Node("Ann", 100, 100), Node("Bob", 130, 110)), []);

        faults.Should().ContainSingle(f => f.Kind == "Overlap" && f.Text.Contains("Ann Fox") && f.Text.Contains("Bob Fox"));
    }

    [Fact]
    public void SomeoneStandingBetweenPartners_IsReported()
    {
        var a = Node("Ann", 100, 100);
        var mid = Node("Mid", 200, 100);
        var b = Node("Bob", 300, 100);
        var couple = new CoupleDto { PersonAId = a.Person.Id, PersonBId = b.Person.Id };

        LayoutHealth.Check(Layout(a, mid, b), [couple]).Should().ContainSingle(f => f.Kind == "BetweenPartners" && f.Text.Contains("Mid Fox"));
    }

    [Fact]
    public void PartnersPlacedFarApart_AreNotAccused()
    {
        var a = Node("Ann", 100, 100);
        var mid = Node("Mid", 400, 100);
        var b = Node("Bob", 800, 100);
        var couple = new CoupleDto { PersonAId = a.Person.Id, PersonBId = b.Person.Id };

        LayoutHealth.Check(Layout(a, mid, b), [couple]).Should().BeEmpty();
    }

    [Fact]
    public void ASmallLayoutOfAThousandPeople_IsCheckedQuickly()
    {
        var nodes = Enumerable.Range(0, 1000).Select(i => Node($"P{i}", i % 40 * 150, i / 40 * 150)).ToArray();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        LayoutHealth.Check(Layout(nodes), []).Should().BeEmpty();

        watch.ElapsedMilliseconds.Should().BeLessThan(2000);
    }

    [Fact]
    public void TheSameProblem_IsReportedOncePerDay_AndANewOneAtOnce()
    {
        var queue = new ProblemQueue();
        var watch = new LayoutWatch(queue, NullLogger<LayoutWatch>.Instance);
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        var one = new[] { new LayoutFault("Overlap", "Ann Fox and Bob Fox are drawn on top of each other") };
        var other = new[] { new LayoutFault("Overlap", "Cy Fox and Dee Fox are drawn on top of each other") };

        watch.Report(one, "X", "/", now).Should().BeTrue();
        watch.Report(one, "X", "/", now.AddHours(1)).Should().BeFalse("the same tree is drawn on every visit");
        watch.Report(other, "X", "/", now.AddHours(1)).Should().BeTrue();
        watch.Report(one, "X", "/", now.AddHours(25)).Should().BeTrue("a day on, an unfixed problem is raised again");
        watch.Report([], "X", "/", now).Should().BeFalse();

        queue.Reader.TryRead(out var first).Should().BeTrue();
        first!.Email.Should().BeTrue();
        first.Problem.Source.Should().Be(LayoutWatch.Source);
        first.Problem.Message.Should().Contain("1 placing problem");
        first.Problem.Detail.Should().Contain("Ann Fox");
    }
}
