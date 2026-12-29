using System.Text.RegularExpressions;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

public class PersonDateDisplayTests
{
    [Theory]
    [Trait("Category", "Regression")]
    [InlineData(1895, 1, 1, "1895")]
    [InlineData(1895, 1, 2, "2 Jan 1895")]
    [InlineData(1895, 12, 1, "1 Dec 1895")]
    public void AnOlderDateOnFirstOfJanuary_ShowsAsTheYearAlone(int year, int month, int day, string expected) =>
        new PersonDto { BirthDate = new DateOnly(year, month, day) }.Born.ToString().Should().Be(expected);

    [Fact]
    public void Age_IsAbout_UnlessBothDatesAreKnownToTheDay()
    {
        PersonDto P(DatePrecision born, DatePrecision died) => new()
        {
            BirthDate = new(1900, 5, 1), BirthDatePrecision = born, DeathDate = new(1980, 6, 1), DeathDatePrecision = died,
        };
        P(DatePrecision.Day, DatePrecision.Day).AgeText.Should().Be("80");
        P(DatePrecision.Year, DatePrecision.Day).AgeText.Should().Be("about 80");
        P(DatePrecision.Day, DatePrecision.AboutYear).AgeText.Should().StartWith("about ");
        new PersonDto().AgeText.Should().BeEmpty();
    }

    [Theory]
    [InlineData("1920-03-04", DatePrecision.Day, "less than a day")]
    [InlineData("1920-09-04", DatePrecision.Day, "less than a year")]
    [InlineData("1920-03-04", DatePrecision.Year, "less than a year")]
    public void SomeoneWhoDiedAsABaby_IsNotSaidToHaveLivedNought(string died, DatePrecision precision, string expected)
    {
        var born = new DateOnly(1920, 3, 4);
        new PersonDto
        {
            BirthDate = born, BirthDatePrecision = DatePrecision.Day,
            DeathDate = DateOnly.Parse(died, System.Globalization.CultureInfo.InvariantCulture), DeathDatePrecision = precision,
        }.AgeText.Should().Be(expected);
    }

    // Formatting BirthDate itself puts an invented "1 Jan" on screen for a date known only to the
    // year. Only the year may be taken straight from it; anything else goes through Born and Died.
    [Fact]
    public void NoScreenOrExport_FormatsAStoredDateItself()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var bad = new Regex(@"\b(Birth|Death|Start|End)Date(!?\.Value|[?!])?\.?(ToString|ToShortDateString|ToLongDateString|ToDateTime)\((?!""yyyy""\))"
                            + @"|@\(?\w+(\.\w+)*\.(Birth|Death|Start|End)Date(\.Value)?\s*[<\)]");
        var files = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".razor") || f.EndsWith(".cs")) &&
                        !Regex.IsMatch(f, @"[\\/](obj|bin|Migrations)[\\/]")).ToList();

        files.Should().HaveCountGreaterThan(100);
        files.SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .Where(x => bad.IsMatch(x.line))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.line.Trim()}")
            .Should().BeEmpty();

        bad.IsMatch("@p.BirthDate?.ToString(\"d MMM yyyy\")").Should().BeTrue("the scan must catch what it is for");
        bad.IsMatch("Died @Person.DeathDate</span>").Should().BeTrue();
        bad.IsMatch("@(p.BirthDate?.ToString(\"yyyy\"))").Should().BeFalse();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FamilyTree.sln"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
