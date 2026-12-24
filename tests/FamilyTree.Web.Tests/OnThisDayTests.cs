using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests;

public class OnThisDayTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);

    private static PersonDto Born(string name, int year, int month = 12, int day = 24, DateOnly? died = null) =>
        new() { Id = Guid.NewGuid(), FirstName = name, LastName = "Small", BirthDate = new(year, month, day), DeathDate = died };

    [Fact]
    public void SaysWhoTurnsWhat_AndRemembersTheDead_LivingFirst()
    {
        var lines = OnThisDay.For(
            [Born("Abe", 1900, died: new(1980, 1, 2)), Born("Nora", 2014), Born("Sam", 2026), Born("Not", 1990, 12, 25)], Today);

        lines.Select(l => l.Text).Should().Equal(
            "Nora Small turns 12 today.", "Sam Small was born today.", "Abe Small was born 126 years ago today.");
    }

    [Fact]
    public void SaysWhoDiedOnThisDate_AfterTheBirthdays()
    {
        var lines = OnThisDay.For([Born("Abe", 1900, 3, 3, died: new(2015, 12, 24)), Born("Nora", 2014)], Today);

        lines.Select(l => l.Text).Should().Equal(
            "Nora Small turns 12 today.", "Remembering Abe Small, who died 11 years ago today.");
    }

    [Fact]
    public void AYearOnlyDate_IsNotABirthday()
    {
        OnThisDay.For([Born("Jan", 1950, 1, 1)], new DateOnly(2027, 1, 1)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void AYearOnlyDate_BringsNoBird_AndIsNotBornThisMonth()
    {
        Birthday.IsToday(Born("Jan", 1950, 1, 1).Born, new DateOnly(2027, 1, 1)).Should().BeFalse();
        FamilyFactsBanner.BornInMonth([Born("Year", 1950, 1, 1), Born("Day", 1951, 1, 9)], 1)
            .Should().ContainSingle().Which.FirstName.Should().Be("Day");
    }

    [Fact]
    public void ABirthdayReallyOnFirstOfJanuary_Counts_OnceRecordedAsTheDay()
    {
        var p = Born("Jan", 1950, 1, 1);
        p.BirthDatePrecision = DatePrecision.Day;
        OnThisDay.For([p], new DateOnly(2027, 1, 1)).Should().ContainSingle().Which.Text.Should().Be("Jan Small turns 77 today.");
    }

    [Fact]
    public void ALeapDayBirthday_IsKeptOn28February()
    {
        OnThisDay.For([Born("Leap", 2000, 2, 29)], new DateOnly(2027, 2, 28))
            .Should().ContainSingle().Which.Text.Should().Be("Leap Small turns 27 today.");
    }
}
