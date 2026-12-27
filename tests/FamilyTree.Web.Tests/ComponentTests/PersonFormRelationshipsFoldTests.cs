using AngleSharp.Dom;
using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// UX/UI review F1 (docs/uxui/, 2026-11-17): adding someone by name alone must not mean scrolling past
// five relationship pickers. Since 2026-12-27 the form is four "hills" with one open at a time: name
// and dates first, Family closed until asked for. A closed hill stays on the page, only hidden.
public class PersonFormRelationshipsFoldTests : ComponentTestBase
{
    public PersonFormRelationshipsFoldTests()
    {
        Services.AddSingleton<IMediumService>(new FakeMediumServiceForPersonForm());
        RenderComponent<MudPopoverProvider>();
    }

    private static PersonDto Relative(string first) => new()
    {
        Id = Guid.NewGuid(), FirstName = first, LastName = "Test",
        ParentIds = [], ChildIds = [], SpouseIds = [], FormerSpouseIds = [], SiblingIds = [],
    };

    private static IElement Hill(IRenderedComponent<PersonForm> cut, string tone) => cut.Find($".ft-hill--{tone}");
    private static bool IsOpen(IRenderedComponent<PersonForm> cut, string tone) =>
        Hill(cut, tone).ClassList.Contains("ft-hill--open");
    private static string Summary(IRenderedComponent<PersonForm> cut, string tone) =>
        Hill(cut, tone).QuerySelector(".ft-hill__summary")!.TextContent.Trim();

    [Fact]
    public void NewPerson_StartsOnNameAndDates_WithFamilyClosed()
    {
        var cut = RenderComponent<PersonForm>(p => p.Add(x => x.AllPeople, [Relative("Ann")]));

        IsOpen(cut, "gold").Should().BeTrue();
        IsOpen(cut, "sage").Should().BeFalse();
        Summary(cut, "sage").Should().Be("No links yet");
    }

    [Fact]
    public async Task OpeningFamily_ClosesTheOthers_AndPressingItAgainClosesIt()
    {
        var cut = RenderComponent<PersonForm>(p => p.Add(x => x.AllPeople, [Relative("Ann")]));

        await ClickAsync(cut.Find(".ft-hill--sage .ft-hill__head"));

        IsOpen(cut, "sage").Should().BeTrue();
        IsOpen(cut, "gold").Should().BeFalse();
        cut.Find(".ft-hill--sage .ft-hill__head").GetAttribute("aria-expanded").Should().Be("true");
        foreach (var label in new[] { "Parents", "Spouses / partners", "Former partners", "Siblings", "Children" })
            Hill(cut, "sage").TextContent.Should().Contain(label);

        await ClickAsync(cut.Find(".ft-hill--sage .ft-hill__head"));

        IsOpen(cut, "sage").Should().BeFalse();
    }

    [Fact]
    public void AClosedFamilyHill_SaysWhoIsInIt()
    {
        var mum = Relative("Mum");
        var child = Relative("Kid");
        var initial = Relative("Self");
        initial.ParentIds = [mum.Id];
        initial.ChildIds = [child.Id];

        var cut = RenderComponent<PersonForm>(p => p
            .Add(x => x.AllPeople, [mum, child, initial])
            .Add(x => x.Initial, FamilyTree.Core.Mappers.PersonMapper.ToUpsertDto(initial))
            .Add(x => x.EditingId, initial.Id));

        Summary(cut, "sage").Should().Be("1 parent, 1 child");
    }

    // A required box inside a closed hill would leave Save doing nothing anyone can see.
    [Fact]
    public async Task SaveWithoutAName_OpensTheHillThatHasTheNameBoxes()
    {
        var cut = RenderComponent<PersonForm>(p => p.Add(x => x.SubmitLabel, "Add person"));
        await ClickAsync(cut.Find(".ft-hill--clay .ft-hill__head"));
        IsOpen(cut, "gold").Should().BeFalse();

        await ClickAsync(cut.FindAll("button").First(b => b.TextContent.Contains("Add person")));

        IsOpen(cut, "gold").Should().BeTrue();
        cut.Markup.Should().Contain("Add a first and last name to save.");
    }
}
