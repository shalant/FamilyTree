using FamilyTree.Shared.Enums;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Layout v6 (2026-12-27): a relative's document joined to the live tree made 150 people, and v5
// drew lines through people and names, with strangers standing between brothers and sisters. Its
// search had run out of tries. This made-up family of the same size and shape showed the same
// faults: under v5, 5 crossings, 4 lines through names and 4 strangers between siblings.
public class LargeTreeTests
{
    [Fact]
    [Trait("Category", "Regression")]
    public void ThreeFamiliesJoinedByMarriage_AreDrawnWithoutTanglingThem()
    {
        var fixture = LayoutFixture.LoadAll().Single(f => f.Name == "large-three-families");
        var (layout, people, couples) = fixture.Layout(new TimelineLayoutEngine());
        var report = LayoutQualityMetrics.Compute(layout, people, couples);

        report.LinesThroughNodes.Should().Be(0);
        report.LinesThroughLabels.Should().BeLessThanOrEqualTo(1);
        report.Crossings.Should().BeLessThanOrEqualTo(2);
        report.NodeOverlaps.Should().Be(0);
        report.LooseCouples.Should().BeEmpty();
        FamilyRuleMetrics.Compute(layout, people).StrangersBetweenSiblings.Should().BeEmpty();
    }

    // Layout v6 (2026-12-27): moving branches alone still left the 150 people it was made for with 5 crossings and lines
    // through a person and four names. A large tree that tangled is now searched again, a part at a
    // time. Two made-up families joined by a marriage, one of them built to be hard: that drew this one
    // with 16 faults.
    [Fact]
    [Trait("Category", "Regression")]
    public void ALargeTreeStillTangled_IsSearchedAgain()
    {
        var fixture = Joined("vanilla-four-generations", "extreme");
        fixture.People.Count.Should().BeGreaterThan(80, "smaller trees are not searched again");
        var (layout, people, couples) = fixture.Layout(new TimelineLayoutEngine());

        var report = LayoutQualityMetrics.Compute(layout, people, couples);
        report.NodeOverlaps.Should().Be(0);
        (report.Crossings + report.MergedLines + report.LinesThroughNodes + report.LinesThroughLabels).Should().BeLessThanOrEqualTo(14);

        // The same tree every time, also when nothing is remembered.
        var again = fixture.Layout(new TimelineLayoutEngine()).Layout;
        again.Nodes.Select(n => (n.Person.Id, n.X)).Should().Equal(layout.Nodes.Select(n => (n.Person.Id, n.X)));
    }

    // Marries a single person with parents in one family to one about the same age in the other.
    private static LayoutFixture Joined(string first, string second)
    {
        var (a, b) = (LayoutFixture.LoadNamed(first), LayoutFixture.LoadNamed(second));
        Guid Other(Guid id) => new([.. id.ToByteArray().Select((x, i) => i == 15 ? (byte)(x ^ 0xB0) : x)]);
        b = b with
        {
            People = [.. b.People.Select(p => p with { Id = Other(p.Id) })],
            Relationships = [.. b.Relationships.Select(r => r with { PersonAId = Other(r.PersonAId), PersonBId = Other(r.PersonBId) })],
        };
        List<LayoutFixture.FixturePerson> Single(LayoutFixture f) => [.. f.People.Where(p => p.BirthDate is not null
            && f.Relationships.Any(r => r.Type == RelationshipType.Parent && r.PersonBId == p.Id)
            && !f.Relationships.Any(r => r.Type == RelationshipType.Spouse && (r.PersonAId == p.Id || r.PersonBId == p.Id))).OrderBy(p => p.Id)];
        var (x, y) = (from p in Single(a) from q in Single(b) select (p, q))
            .MinBy(t => Math.Abs(t.p.BirthDate!.Value.Year - t.q.BirthDate!.Value.Year));
        return new($"{first} and {second}", null, null, [.. a.People, .. b.People],
            [.. a.Relationships, .. b.Relationships, new(x.Id, y.Id, RelationshipType.Spouse, null)]);
    }
}
