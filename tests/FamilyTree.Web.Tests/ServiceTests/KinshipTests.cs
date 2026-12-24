using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

public class KinshipTests
{
    private readonly Dictionary<string, PersonDto> _people = new();

    private PersonDto P(string name, Gender gender = Gender.Unknown)
    {
        if (!_people.TryGetValue(name, out var p))
            _people[name] = p = new PersonDto
            {
                Id = Guid.NewGuid(), FirstName = name, Gender = gender,
                ParentIds = [], ChildIds = [], SpouseIds = [], FormerSpouseIds = [], SiblingIds = [],
            };
        return p;
    }

    private void Child(string child, Gender gender, params string[] parents)
    {
        var c = P(child, gender);
        foreach (var name in parents)
        {
            c.ParentIds!.Add(P(name).Id);
            P(name).ChildIds!.Add(c.Id);
        }
    }

    private void Married(string a, string b, bool ended = false)
    {
        (ended ? P(a).FormerSpouseIds : P(a).SpouseIds)!.Add(P(b).Id);
        (ended ? P(b).FormerSpouseIds : P(b).SpouseIds)!.Add(P(a).Id);
    }

    public KinshipTests()
    {
        const Gender M = Gender.Male, F = Gender.Female;
        P("Conrad", M); P("Vera", F); P("Carol", F); P("Ines", F); P("Tom", M); P("Lil", F);
        Married("Conrad", "Vera");
        Child("Frank", M, "Conrad", "Vera");
        Child("Judith", F, "Conrad", "Vera");
        Married("Frank", "Carol");
        Married("Frank", "Ines", ended: true);
        Child("Dana", F, "Frank", "Carol");
        Child("Peter", M, "Frank", "Ines");
        Child("Simon", M, "Judith");
        Child("Nora", F, "Dana");
        Child("Sam", Gender.Unknown, "Simon");
        Child("Max", M, "Sam");
        Child("Rita", F, "Lil");          // Carol's family
        Child("Carol", F, "Lil");
        Married("Simon", "Tom");
        // Bill is Conrad's brother by a sibling link only: no parents recorded.
        P("Bill", M);
        P("Bill").SiblingIds!.Add(P("Conrad").Id);
        P("Conrad").SiblingIds!.Add(P("Bill").Id);
    }

    [Theory]
    [InlineData("Frank", "Frank", "This is you")]
    [InlineData("Frank", "Vera", "Your mother")]
    [InlineData("Nora", "Conrad", "Your great-grandfather")]
    [InlineData("Conrad", "Nora", "Your great-granddaughter")]
    [InlineData("Frank", "Judith", "Your sister")]
    [InlineData("Dana", "Peter", "Your half-brother")]
    [InlineData("Dana", "Judith", "Your aunt")]
    [InlineData("Frank", "Simon", "Your nephew")]
    [InlineData("Dana", "Simon", "Your cousin")]
    [InlineData("Nora", "Simon", "Your mother's cousin")]
    [InlineData("Dana", "Sam", "Your cousin's child")]
    [InlineData("Nora", "Sam", "Your second cousin")]
    [InlineData("Frank", "Bill", "Your uncle")]
    [InlineData("Frank", "Carol", "Your wife")]
    [InlineData("Frank", "Ines", "Your former wife")]
    [InlineData("Frank", "Rita", "Your wife's sister")]
    [InlineData("Frank", "Lil", "Your wife's mother")]
    [InlineData("Vera", "Carol", "Your son's wife")]
    [InlineData("Peter", "Carol", "Your father's wife")]
    [InlineData("Dana", "Tom", "Your cousin's husband")]
    [InlineData("Carol", "Tom", "Your husband's nephew's husband")]
    public void SaysItInPlainWords(string me, string other, string expected) =>
        Kinship.Describe(_people.Values, P(me).Id, P(other).Id).Should().Be(expected);

    [Theory]
    [InlineData("Nora", "Simon", "Nora,Dana,Frank,Conrad,Judith,Simon")]
    [InlineData("Frank", "Bill", "Frank,Conrad,Bill")]
    [InlineData("Frank", "Rita", "Frank,Carol,Lil,Rita")]
    [InlineData("Peter", "Carol", "Peter,Frank,Carol")]
    public void ThePath_StepsThroughEachRelative(string me, string other, string expected)
    {
        var path = Kinship.Find(_people.Values, P(me).Id, P(other).Id)!.Path;
        var names = path.Select(id => _people.Values.Single(p => p.Id == id).FirstName).ToList();

        // Vera is as good a way up as Conrad, so either parent may carry the line.
        string.Join(",", names).Replace("Vera", "Conrad").Should().Be(expected);
    }

    [Fact]
    public void SaysNothing_WhenThereIsNoLink()
    {
        P("Stranger");

        Kinship.Describe(_people.Values, P("Frank").Id, P("Stranger").Id).Should().BeNull();
    }

    [Fact]
    public void ALoopInTheData_DoesNotHang()
    {
        Child("Conrad", Gender.Male, "Nora");

        Kinship.Describe(_people.Values, P("Frank").Id, P("Judith").Id).Should().NotBeNull();
    }
}
