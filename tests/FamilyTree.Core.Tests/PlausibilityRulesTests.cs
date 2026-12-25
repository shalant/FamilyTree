using FamilyTree.Core.Services;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Outreach readiness A3 (2026-10-25): impossible dates are errors, implausible ones warnings.
public class PlausibilityRulesTests
{
    private static readonly DateOnly ChildBorn = new(1950, 6, 15);

    private static LifeDates Child => new("Kid Test", Day(ChildBorn), null, Gender.Unknown);

    private static LifeDates Parent(DateOnly? born, DateOnly? died = null, Gender gender = Gender.Unknown) =>
        new("Parent Test", Day(born), Day(died), gender);

    private static KnownDate? Day(DateOnly? d) => KnownDate.Of(d, DatePrecision.Day);
    private static KnownDate? Known(string typed) => KnownDate.TryParse(typed, out var d, out var e) ? d : throw new ArgumentException(e);


    private static List<PlausibilityFinding> Check(LifeDates parent) =>
        PlausibilityRules.CheckParentChild(parent, Child).ToList();

    [Fact]
    public void ParentBornAfterTheChild_IsAnError()
    {
        Check(Parent(ChildBorn.AddDays(1))).Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Error);
        Check(Parent(ChildBorn)).Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Error);
    }

    // A baby who died on the day they were born was refused when both dates were exact (2026-12-24).
    [Theory]
    [Trait("Category", "Regression")]
    [InlineData("March 4, 1920", "March 4, 1920", true)]
    [InlineData("December 31, 1920", "1920", true)]
    [InlineData("March 4, 1920", "March 3, 1920", false)]
    public void Death_MayBeOnTheDayOfBirth_ButNotBeforeIt(string born, string died, bool allowed) =>
        PlausibilityRules.CheckRecordedDates(Known(born), Known(died), new DateOnly(2026, 1, 1))
            .Should().HaveCount(allowed ? 0 : 1);

    [Theory]
    [InlineData(11, true)]
    [InlineData(12, false)]
    [InlineData(80, false)]
    [InlineData(81, true)]
    public void ParentAge_OutsideTwelveToEighty_IsAWarning(int age, bool warned)
    {
        var findings = Check(Parent(ChildBorn.AddYears(-age)));
        findings.Should().NotContain(f => f.Severity == PlausibilitySeverity.Error);
        findings.Any(f => f.Severity == PlausibilitySeverity.Warning).Should().Be(warned);
    }

    [Fact]
    public void ParentAge_UsesTheWholeDates_NotJustTheYears()
    {
        // Born 1938-12-31: still 11 on 1950-06-15, though 1950 - 1938 = 12.
        Check(Parent(new DateOnly(1938, 12, 31))).Should().ContainSingle(f => f.Message.Contains("would have been 11"));
    }

    [Fact]
    public void MotherOverFiftyFive_IsAWarning_ButAFatherIsNot()
    {
        Check(Parent(ChildBorn.AddYears(-56), gender: Gender.Female))
            .Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Warning);
        Check(Parent(ChildBorn.AddYears(-56), gender: Gender.Male)).Should().BeEmpty();
        Check(Parent(ChildBorn.AddYears(-55), gender: Gender.Female)).Should().BeEmpty();
    }

    [Fact]
    public void ChildBornAfterTheMothersDeath_IsAnError_ButOnTheSameDayIsNot()
    {
        Check(Parent(new DateOnly(1920, 1, 1), ChildBorn.AddDays(-1), Gender.Female))
            .Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Error);
        Check(Parent(new DateOnly(1920, 1, 1), ChildBorn, Gender.Female)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(Gender.Male)]
    [InlineData(Gender.Unknown)]
    public void ChildBornAfterAFathersDeath_IsAWarningOnlyAfterAYear(Gender gender)
    {
        Check(Parent(new DateOnly(1920, 1, 1), ChildBorn.AddMonths(-11), gender)).Should().BeEmpty();
        Check(Parent(new DateOnly(1920, 1, 1), ChildBorn.AddMonths(-13), gender))
            .Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Warning);
    }

    [Fact]
    public void MissingDates_GiveNoFindings()
    {
        Check(Parent(null)).Should().BeEmpty();
        PlausibilityRules.CheckParentChild(Parent(new DateOnly(1920, 1, 1)), Child with { BirthDate = null })
            .Should().BeEmpty();
    }

    [Fact]
    public void OverAHundredAndTenWithNoDeathDate_IsAWarning()
    {
        var today = new DateOnly(2026, 10, 25);
        PlausibilityRules.CheckPerson(new LifeDates("Old Test", Day(new DateOnly(1915, 1, 1)), null, null), today)
            .Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Warning && f.Message.Contains("111"));
        PlausibilityRules.CheckPerson(new LifeDates("Old Test", Day(new DateOnly(1917, 1, 1)), null, null), today)
            .Should().BeEmpty();
    }

    [Fact]
    public void DyingOverAHundredAndTen_IsAWarning()
    {
        var today = new DateOnly(2026, 10, 25);
        PlausibilityRules.CheckPerson(new LifeDates("Old Test", Day(new DateOnly(1800, 1, 1)), Day(new DateOnly(1915, 1, 1)), null), today)
            .Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Warning);
        PlausibilityRules.CheckPerson(new LifeDates("Old Test", Day(new DateOnly(1800, 1, 1)), Day(new DateOnly(1900, 1, 1)), null), today)
            .Should().BeEmpty();
    }

    // Dates known only to the month or year (2026-12-24): refused only when no day they could
    // mean would do, and never judged as if "1920" were 1 January.
    [Theory]
    [InlineData("1920", null, "1920", Gender.Unknown, "about 0")]                     // possible in days, but absurd: ask
    [InlineData("1921", null, "1920", Gender.Unknown, "refused")]
    [InlineData("about 1921", null, "about 1920", Gender.Unknown, "refused")]         // no parent is that close, however rough
    [InlineData("March 1920", null, "March 4, 1920", Gender.Unknown, "about 0")]
    [InlineData("April 1920", null, "March 1920", Gender.Unknown, "refused")]
    [InlineData("1938", null, "1950", Gender.Unknown, "")]                            // 11 to 12: could be fine
    [InlineData("1939", null, "1950", Gender.Unknown, "about 11")]
    [InlineData("1900", "1950", "June 15, 1950", Gender.Female, "")]                  // died later that year
    [InlineData("1900", "1949", "June 15, 1950", Gender.Female, "refused")]
    [InlineData("1900", "about 1946", "June 15, 1950", Gender.Female, "before")]      // within the leeway: ask
    [InlineData("1900", "about 1944", "June 15, 1950", Gender.Female, "refused")]
    public void PartlyKnownDates_AreJudgedByEveryDayTheyCouldMean(
        string parentBorn, string? parentDied, string childBorn, Gender gender, string expected)
    {
        var findings = PlausibilityRules.CheckParentChild(
            new("Parent Test", Known(parentBorn), parentDied is null ? null : Known(parentDied), gender),
            new("Kid Test", Known(childBorn), null, null)).ToList();

        if (expected == "") findings.Should().BeEmpty();
        else if (expected == "refused") findings.Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Error);
        else findings.Should().ContainSingle(f => f.Severity == PlausibilitySeverity.Warning && f.Message.Contains(expected));
    }

    [Theory]
    [InlineData("1920", "1920", true)]          // a baby, with only the year known: refused until 2026-12-24
    [InlineData("1920", "March 1920", true)]
    [InlineData("1921", "1920", false)]
    [InlineData("about 1921", "1920", false)]
    [InlineData("2026", null, true)]            // this year isn't the future
    [InlineData("November 2026", null, false)]
    [InlineData("about 2027", null, false)]
    [InlineData("1800", null, true)]
    [InlineData("1799", null, false)]
    public void APersonsOwnPartlyKnownDates(string born, string? died, bool allowed) =>
        PlausibilityRules.CheckRecordedDates(Known(born), died is null ? null : Known(died), new DateOnly(2026, 10, 25))
            .Any().Should().Be(!allowed);

    [Theory]
    [InlineData("2000-03-10", "2010-03-09", 9)]
    [InlineData("2000-03-10", "2010-03-10", 10)]
    public void AgeOn_CountsWholeYears(string born, string on, int expected) =>
        PlausibilityRules.AgeOn(DateOnly.Parse(born), DateOnly.Parse(on)).Should().Be(expected);
}
