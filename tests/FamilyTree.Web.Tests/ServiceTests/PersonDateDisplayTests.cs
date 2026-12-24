using FamilyTree.Shared.DTOs.Person;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

public class PersonDateDisplayTests
{
    [Theory]
    [Trait("Category", "Regression")]
    [InlineData(1895, 1, 1, "1895")]
    [InlineData(1895, 1, 2, "2 Jan 1895")]
    [InlineData(1895, 12, 1, "1 Dec 1895")]
    public void FirstOfJanuaryShowsAsTheYearAlone(int year, int month, int day, string expected) =>
        Assert.Equal(expected, PersonDto.FormatDate(new DateOnly(year, month, day)));
}
