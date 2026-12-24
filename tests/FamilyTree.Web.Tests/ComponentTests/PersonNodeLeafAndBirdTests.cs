using Bunit;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Leaf motifs (2026-12-21): a person with no photo is a leaf in one of five stable colours, and a
// living person's birthday brings a small bird. Neither may change a node's box or its click.
public class PersonNodeLeafAndBirdTests : ComponentTestBase
{
    private static readonly DateOnly June1 = new(2026, 6, 1);

    private static PersonDto Person(Guid? id = null, int? died = null, DateOnly? born = null, string? photo = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        FirstName = "Marc",
        LastName = "Rosenberg",
        BirthDate = born ?? new DateOnly(1948, 6, 1),
        DeathDate = died is null ? null : new DateOnly(died.Value, 3, 2),
        ProfilePhotoUrl = photo,
    };

    private IRenderedComponent<PersonNode> Render(PersonDto p, DateOnly today = default) =>
        RenderComponent<PersonNode>(c => c
            .Add(x => x.Person, p).Add(x => x.Left, 10).Add(x => x.Top, 10).Add(x => x.Size, 60)
            .Add(x => x.RelativeDepth, 1).Add(x => x.IsFocus, false).Add(x => x.Today, today));

    [Fact]
    [Trait("Category", "Regression")]
    public void LeafColours_SpreadEvenly_EvenWhenIdsShareTheirLastByte()
    {
        // Found live on the dev tree 2026-12-21: ids made in a burst share most bytes, and picking from
        // the last byte alone put the same colour on 53 of 68 leaves.
        var ids = Enumerable.Range(0, 500).Select(n =>
        {
            var b = Guid.NewGuid().ToByteArray();
            b[15] = 7;
            b[14] = 3;
            return new Guid(b);
        }).ToList();

        var counts = ids.GroupBy(PersonNode.LeafColorIndex).ToDictionary(g => g.Key, g => g.Count());

        counts.Keys.Should().BeEquivalentTo(new[] { 0, 1, 2, 3, 4 });
        counts.Values.Should().OnlyContain(c => c > 50 && c < 150);
        ids.Count(PersonNode.LeafLeansTheOtherWay).Should().BeInRange(190, 310);
    }

    [Fact]
    public void PersonWithNoPhoto_IsALeaf_AndPersonWithAPhotoIsNot()
    {
        Render(Person()).Find(".person-node").ClassList.Should().Contain("person-node--leaf");
        Render(Person(photo: "/media/p.jpg")).Find(".person-node").ClassList.Should().NotContain("person-node--leaf");
    }

    [Fact]
    public void Leaf_KeepsTheSameBox_SoNoLineMovesOffIt()
    {
        var style = Render(Person()).Find(".person-node").GetAttribute("style")!;

        style.Should().Contain("left:10px").And.Contain("top:10px").And.Contain("width:60px").And.Contain("height:60px");
    }

    [Fact]
    public void GrowDelay_IsSetOnTheNodeAndBothLabels_ForTheOnceADayIntro()
    {
        var cut = RenderComponent<PersonNode>(c => c
            .Add(x => x.Person, Person()).Add(x => x.Left, 10).Add(x => x.Top, 10).Add(x => x.Size, 60)
            .Add(x => x.RelativeDepth, 1).Add(x => x.IsFocus, false).Add(x => x.GrowDelay, 1.3));

        cut.Find(".person-node").GetAttribute("style").Should().Contain("--d:1.30s");
        cut.Find(".person-label--name").GetAttribute("style").Should().Contain("--d:1.30s");
        cut.Find(".person-label--year").GetAttribute("style").Should().Contain("--d:1.30s");
    }

    [Fact]
    public void LeafColour_ComesFromAFiveTokenPalette_AndNeverChangesForTheSamePerson()
    {
        var id = Guid.NewGuid();
        var first = Render(Person(id)).Find(".person-node").GetAttribute("style")!;
        var again = Render(Person(id)).Find(".person-node").GetAttribute("style")!;

        again.Should().Be(first);
        first.Should().Contain($"var(--ft-leaf-tint-{PersonNode.LeafColorIndex(id)})");
    }

    [Fact]
    public void AboutHalfTheLeaves_LeanTheOtherWay_AndTheSamePersonAlwaysDoes()
    {
        var ids = Enumerable.Range(0, 400).Select(_ => Guid.NewGuid()).ToList();

        var flipped = ids.Count(PersonNode.LeafLeansTheOtherWay);

        flipped.Should().BeInRange(140, 260);
        ids.Take(20).Should().OnlyContain(id => PersonNode.LeafLeansTheOtherWay(id) == PersonNode.LeafLeansTheOtherWay(id));
    }

    [Fact]
    public void FlippedLeaf_GetsTheFlipClass_AndAPhotoNever()
    {
        var flipId = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).First(PersonNode.LeafLeansTheOtherWay);
        var straightId = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).First(i => !PersonNode.LeafLeansTheOtherWay(i));

        Render(Person(flipId)).Find(".person-node").ClassList.Should().Contain("person-node--leaf-flip");
        Render(Person(straightId)).Find(".person-node").ClassList.Should().NotContain("person-node--leaf-flip");
        Render(Person(flipId, photo: "/media/p.jpg")).Find(".person-node").ClassList.Should().NotContain("person-node--leaf-flip");
    }

    [Fact]
    public void LeafColourIndex_StaysInRange_AndUsesEveryColourAcrossAFamily()
    {
        var indexes = Enumerable.Range(0, 200).Select(_ => PersonNode.LeafColorIndex(Guid.NewGuid())).ToList();

        indexes.Should().OnlyContain(i => i >= 0 && i < 5);
        indexes.Distinct().Should().HaveCount(5);
    }

    [Fact]
    public void LivingPerson_OnTheirBirthday_GetsABird_AndTheTooltipSaysSo()
    {
        var cut = Render(Person(), today: June1);

        cut.Find(".person-bird").GetAttribute("aria-label").Should().Be("Birthday today");
        cut.Find(".person-node").GetAttribute("title").Should().EndWith(". Birthday today");
        cut.Find(".person-node").GetAttribute("aria-label").Should().Contain("Birthday today");
    }

    [Fact]
    public void NoBird_OnAnotherDay_WhenDeceased_OrWhenTodayIsUnknown()
    {
        Render(Person(), today: new DateOnly(2026, 6, 2)).FindAll(".person-bird").Should().BeEmpty();
        Render(Person(died: 2005), today: June1).FindAll(".person-bird").Should().BeEmpty();
        Render(Person()).FindAll(".person-bird").Should().BeEmpty();
    }

    [Fact]
    public void NoBird_ForSomeoneWithNoBirthDate()
    {
        var p = Person();
        p.BirthDate = null;

        Render(p, today: June1).FindAll(".person-bird").Should().BeEmpty();
    }
}

public class BirthdayTests
{
    [Theory]
    [InlineData(1948, 6, 1, 2026, 6, 1, true)]
    [InlineData(1948, 6, 1, 2026, 6, 2, false)]
    [InlineData(1948, 6, 1, 2026, 7, 1, false)]
    [InlineData(2000, 2, 29, 2028, 2, 29, true)]   // leap year: the real day
    [InlineData(2000, 2, 29, 2027, 2, 28, true)]   // no 29th: kept on the 28th
    [InlineData(2000, 2, 29, 2027, 3, 1, false)]
    [InlineData(1948, 2, 28, 2027, 2, 28, true)]
    public void IsToday_MatchesTheAnniversary(int by, int bm, int bd, int ty, int tm, int td, bool expected) =>
        Birthday.IsToday(new KnownDate(new DateOnly(by, bm, bd), DatePrecision.Day), new DateOnly(ty, tm, td)).Should().Be(expected);

    [Fact]
    public void IsToday_IsFalse_WithNoBirthDate_OrAnUnsetToday()
    {
        Birthday.IsToday(null, new DateOnly(2026, 6, 1)).Should().BeFalse();
        Birthday.IsToday(new KnownDate(new DateOnly(1948, 1, 1), DatePrecision.Day), default).Should().BeFalse();
    }
}
