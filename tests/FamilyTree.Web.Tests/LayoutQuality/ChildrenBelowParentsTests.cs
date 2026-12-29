using FamilyTree.Shared.Enums;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Asked for 2026-12-27, looking at the live tree: "generally, kids should show below their parents".
// Everyone here is made up.
public class ChildrenBelowParentsTests
{
    private readonly List<LayoutFixture.FixturePerson> _people = [];
    private readonly List<LayoutFixture.FixtureRelationship> _links = [];

    private Guid Person(string name, int? born)
    {
        var id = new Guid(_people.Count + 1, 0, 0, new byte[8]);
        _people.Add(new(id, name, "Test", born is { } y ? new DateOnly(y, 1, 1) : null));
        return id;
    }

    private void Married(Guid a, Guid b) => _links.Add(new(a, b, RelationshipType.Spouse, null));
    private Guid Child(string name, int? born, params Guid[] parents)
    {
        var id = Person(name, born);
        foreach (var p in parents) _links.Add(new(p, id, RelationshipType.Parent, null));
        return id;
    }

    private LayoutFixture Family() => new("made up", null, null, _people, _links);

    // A couple with three families beside them: hers, his brothers', and the one a daughter married
    // into. There are only two sides, and the search used to send the daughters half a tree away,
    // past the brothers' children, because each person between two siblings was charged for.
    [Fact]
    [Trait("Category", "Regression")]
    public void ACoupleBetweenThreeFamilies_KeepsItsDaughtersBelowIt()
    {
        var (herFather, herMother) = (Person("Hf", 1895), Person("Hm", 1897));
        Married(herFather, herMother);
        var wife = Child("Wife", 1923, herFather, herMother);
        foreach (var (name, born) in new[] { ("Sis", 1921), ("Bro", 1925), ("Kid", 1930) })
        {
            var sibling = Child(name, born, herFather, herMother);
            if (name == "Kid") continue;
            var partner = Person(name + "p", born);
            Married(sibling, partner);
            Child(name + "c", born + 28, sibling, partner);
        }
        var (father, mother) = (Person("F", 1896), Person("M", 1898));
        Married(father, mother);
        var husband = Child("Husband", 1922, father, mother);
        Married(husband, wife);
        foreach (var (name, born) in new[] { ("One", 1924), ("Two", 1926), ("Three", 1921), ("Four", 1925) })
        {
            var brother = Child(name, born, father, mother);
            var partner = Person(name + "p", born);
            Married(brother, partner);
            if (name is "Three" or "Four") continue; // so either order draws some crossings
            foreach (var k in new[] { "a", "b" }) Child(name + k, born + 27, brother, partner);
        }
        var older = Child("Older", 1950, husband, wife);
        var younger = Child("Younger", 1955, husband, wife);
        Child("Middle", 1952, husband, wife);
        var (lawF, lawM) = (Person("Lf", 1919), Person("Lm", 1921));
        Married(lawF, lawM);
        Child("Law", 1951, lawF, lawM);
        var son = Child("Son", 1948, lawF, lawM);
        Married(son, older);
        Child("Ga", 1978, son, older);
        Child("Gb", 1981, son, older);

        var engine = new TimelineLayoutEngine();
        var (first, people, couples) = Family().Layout(engine);

        // Her family, his brothers', the couple, the in-laws; or the couple before the brothers, with the
        // daughters past them beside the in-laws. The first keeps the daughters below their parents.
        var names = _people.ToDictionary(p => p.Id, p => p.FirstName);
        double Score(string[] order) => engine.FindBetter(people, couples,
            [names.ToDictionary(n => n.Key, n => 100.0 * Array.FindIndex(order, o => o.Split(' ').Contains(n.Value)))], 1, 1).ShownScore;
        string[] hers = ["Kid", "Sisp Sisc", "Hf Sis", "Hm Bro", "Brop Broc"],
            brothers = ["Onep Onea", "One Oneb", "Twop Twoa", "Two Twob", "Threep", "F Three", "M Fourp", "Four"],
            laws = ["Son Gb", "Lf", "Lm Law"];
        Score([.. hers, .. brothers, "Wife Younger", "Husband Middle", "Older Ga", .. laws]).Should()
            .BeLessThan(Score([.. hers, "Wife", "Husband", .. brothers, "Younger", "Middle", "Older Ga", .. laws]));

        var found = LayoutImprover.Search(engine, people, couples, [first.Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X)], 4, 1, () => true, null);
        var layout = engine.ComputeKept(people, couples, null, null, new("test", found.Places));

        var at = layout.Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X);
        var above = (at[husband] + at[wife]) / 2;
        Math.Abs(at[older] - above).Should().BeLessThanOrEqualTo(300);
        Math.Abs(at[younger] - above).Should().BeLessThanOrEqualTo(300);
        var report = LayoutQualityMetrics.Compute(layout, people, couples);
        (report.LinesThroughNodes + report.LinesThroughLabels + report.MergedLines).Should().Be(0);
        report.Crossings.Should().BeLessThanOrEqualTo(1);
    }

    // Where three large families meet at one couple, somebody's line has to be long. On the live tree
    // (2026-12-28) it was a daughter's, half the tree from her parents. It should be an older one.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(50, 1)]
    [InlineData(75, 0.6)]
    [InlineData(100, 0.2)]
    [InlineData(180, 0.2)]
    public void StandingFarFromParents_CostsLessTheOlderSomeoneIs(double yearsAboveYoungest, double share) =>
        TimelineLayoutEngine.CostOfDistance(yearsAboveYoungest).Should().BeApproximately(share, 0.001);

    // Two siblings, one of them with parents on the tree. The link rises along that one's own line, which
    // counted as lying on another family's, so a straight line through everybody in between won instead.
    [Fact]
    [Trait("Category", "Regression")]
    public void ASiblingLink_GoesOverThePeopleBetween_WhenOneSiblingHasParentsHere()
    {
        var (p, q) = (Person("P", 1895), Person("Q", 1897));
        Married(p, q);
        var left = Child("Left", 1922, p, q);
        var (g, h) = (Person("G", 1895), Person("H", 1897));
        Married(g, h);
        var (a, b, c) = (Child("A", 1922, g, h), Child("B", 1922, g, h), Child("C", 1922, g, h));
        var right = Person("Right", 1922);
        Married(c, right);
        _links.Add(new(left, right, RelationshipType.Sibling, null));

        var engine = new TimelineLayoutEngine();
        var (_, people, couples) = Family().Layout(engine);
        Dictionary<Guid, double> places = new() { [p] = 0, [q] = 200, [left] = 100, [g] = 500, [h] = 700, [a] = 450, [b] = 600, [c] = 750, [right] = 950 };
        var layout = engine.ComputeKept(people, couples, null, null, new("test", places));

        var at = layout.Nodes.ToDictionary(n => n.Person.Id, n => n.X);
        Math.Sign(at[a] - at[left]).Should().Be(Math.Sign(at[right] - at[a]), "the people in between have to be in between for this to test anything");
        LayoutQualityMetrics.Compute(layout, people, couples).LinesThroughNodes.Should().Be(0);
    }
}
