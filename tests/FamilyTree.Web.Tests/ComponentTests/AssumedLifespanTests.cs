using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class AssumedLifespanTests : ComponentTestBase
{
    public AssumedLifespanTests()
    {
        Services.AddSingleton<ToastService>();
        Services.AddSingleton<IMediumService>(new FakeMediumService());
        Services.AddSingleton<IStoryService>(new FakeStoryService());
    }

    private static PersonDto Born(int yearsAgo, int? diedYearsAgo = null)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return new PersonDto
        {
            Id = Guid.NewGuid(),
            FirstName = "Vera",
            LastName = "Hallam",
            BirthDate = today.AddYears(-yearsAgo),
            DeathDate = diedYearsAgo is { } d ? today.AddYears(-d) : null,
        };
    }

    [Theory]
    [InlineData(100, null, false, 100)] // a living centenarian stays living
    [InlineData(101, null, true, 100)]
    [InlineData(159, null, true, 100)]
    [InlineData(159, 50, false, 109)]   // a recorded death date is never overruled
    public void NoDeathDate_AndOverAHundred_IsPresumedDeadAtAHundred(int born, int? died, bool presumed, int age)
    {
        var person = Born(born, died);

        person.IsPresumedDeceased.Should().Be(presumed);
        person.IsDeceased.Should().Be(presumed || died is not null);
        person.Age.Should().Be(age);
    }

    [Fact]
    public void NoDates_AssumesNothing()
    {
        var person = new PersonDto();

        person.IsDeceased.Should().BeFalse();
        person.Age.Should().BeNull();
    }

    [Theory]
    [InlineData(159, true)]
    [InlineData(40, false)]
    public void Drawer_SaysWhenTheSpanWasAssumed(int born, bool noted)
    {
        var popovers = RenderComponent<MudBlazor.MudPopoverProvider>();
        var drawer = RenderComponent<PersonDetailDrawer>(p => p.Add(x => x.Person, Born(born)));

        (popovers.Markup + drawer.Markup).Contains(PersonDto.AssumedLifespanNote).Should().Be(noted);
    }
}
