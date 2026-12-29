using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// The engine searches for the arrangement whose drawing scores best, so what it draws must be
// what it scored. On the live tree (2026-12-24) it wasn't: spacing and bar heights were worked
// out again with the real circle sizes, which depend on who is focused, and a mirrored tree was
// solved again from mirrored rows. An arrangement scored with 2 crossings was drawn with 9, and
// clicking people moved the count between 1 and 8.
public class DrawnAsScoredTests
{
    public static TheoryData<string> Fixtures => [.. Directory.GetFiles(LayoutFixture.FixturesDirectory, "*.json").Order().Select(p => Path.GetFileNameWithoutExtension(p)!)];

    [Theory, MemberData(nameof(Fixtures)), Trait("Category", "Regression")]
    public void WhoIsFocused_MovesNobodyAndNoBar(string name)
    {
        var fixture = LayoutFixture.LoadNamed(name);
        string Drawing(Guid focus)
        {
            var layout = (fixture with { Focus = focus }).Layout(new TimelineLayoutEngine()).Layout;
            return string.Join("\n",
                layout.Nodes.OrderBy(n => n.Person.Id).Select(n => $"{n.Person.FirstName} {n.X},{n.Y}")
                    .Concat(layout.Connectors.Select(c => $"bar {c.Span?.Y}"))
                    .Concat(layout.SiblingLinks.Select(l => $"link {l.AX}-{l.BX} {l.BarY}")));
        }

        var first = Drawing(fixture.People[0].Id);
        foreach (var person in fixture.People.Skip(1))
            Drawing(person.Id).Should().Be(first, $"focusing {person.FirstName} must not change the drawing");
    }

    // The search is the slow part of the first load, so it happens once for the whole family.
    [Fact]
    public void WhoIsSignedIn_DoesNotStartANewSearch()
    {
        // Ids nobody else uses, so no other test has already searched for this family.
        var (dad, mum, me) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        List<PersonDto> people = [Person(dad, "Dan", 1950), Person(mum, "Mia", 1952), Person(me, "Kit", 1980)];
        people[2].ParentIds = [dad, mum];
        people[0].ChildIds = [me];
        people[1].ChildIds = [me];
        var couples = CoupleHelper.Derive(people);

        var first = new TimelineLayoutEngine();
        first.ComputeLayout(people, couples, me, anchorPersonId: me);
        var second = new TimelineLayoutEngine();
        second.ComputeLayout(people, couples, dad, anchorPersonId: dad);

        first.Searches.Should().Be(1);
        second.Searches.Should().Be(0);

        static PersonDto Person(Guid id, string name, int born) =>
            new() { Id = id, FirstName = name, LastName = "Sharing", BirthDate = new DateOnly(born, 1, 1) };
    }

    // The anchor only decides which side of the family goes on the left.
    [Theory, MemberData(nameof(Fixtures)), Trait("Category", "Regression")]
    public void WhoIsSignedIn_GivesTheSameDrawingOrItsMirrorImage(string name)
    {
        var fixture = LayoutFixture.LoadNamed(name);
        int[] Xs(Guid? anchor)
        {
            var layout = (fixture with { Anchor = anchor }).Layout(new TimelineLayoutEngine()).Layout;
            // Unconnected families are mirrored one by one, so compare the first one's people.
            var end = layout.ComponentDividers.Count > 0 ? layout.ComponentDividers.Min(d => d.X) : int.MaxValue;
            var nodes = layout.Nodes.Where(n => n.X < end).OrderBy(n => n.Person.Id).ToList();
            var left = nodes.Min(n => n.X);
            return [.. nodes.Select(n => n.X - left)];
        }

        var plain = Xs(null);
        var mirror = plain.Select(x => plain.Max() - x).ToArray();
        // A few anchors are enough, and each is a new search.
        foreach (var anchor in fixture.People.Where((_, i) => i % Math.Max(1, fixture.People.Count / 5) == 0))
        {
            var xs = Xs(anchor.Id);
            bool Same(int[] other) => xs.Zip(other).All(t => Math.Abs(t.First - t.Second) <= 1); // rounding
            (Same(plain) || Same(mirror)).Should().BeTrue($"signing in as {anchor.FirstName} must not rearrange {name}");
        }
    }
}
