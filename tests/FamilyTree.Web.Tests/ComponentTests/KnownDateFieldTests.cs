using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Dates typed as they are known (2026-12-24), through the real person form.
public class KnownDateFieldTests : ComponentTestBase
{
    private readonly List<PersonUpsertDto> _submitted = [];

    public KnownDateFieldTests()
    {
        Services.AddSingleton<IMediumService>(new NoPhotosMediumService());
        RenderComponent<MudPopoverProvider>();
    }

    private IRenderedComponent<PersonForm> Render(PersonUpsertDto initial) =>
        RenderComponent<PersonForm>(p => p
            .Add(x => x.Initial, initial)
            .Add(x => x.AllPeople, [])
            .Add(x => x.OnSubmit, EventCallback.Factory.Create<PersonUpsertDto>(this, d => _submitted.Add(d))));

    private static PersonUpsertDto Ada(DateOnly? born = null, DatePrecision p = default) =>
        new() { FirstName = "Ada", LastName = "Arden", BirthDate = born, BirthDatePrecision = p };

    private const string BirthBox = "input[aria-label='Date of birth']";

    private Task Save(IRenderedComponent<PersonForm> cut) =>
        ClickAsync(cut.FindAll("button").First(b => b.TextContent.Trim() is "Save" or "Save anyway"));

    [Theory]
    [InlineData("1970", "1970", "1970-01-01", DatePrecision.Year)]
    [InlineData("c. 1970", "about 1970", "1970-01-01", DatePrecision.AboutYear)]
    [InlineData("3/1970", "March 1970", "1970-03-01", DatePrecision.Month)]
    [InlineData("3/4/1970", "March 4, 1970", "1970-03-04", DatePrecision.Day)]
    [InlineData("1/1/1970", "January 1, 1970", "1970-01-01", DatePrecision.Day)]
    public async Task ATypedDate_IsRewrittenInWords_AndSavedWithHowExactItIs(string typed, string shown, string date, DatePrecision p)
    {
        var cut = Render(Ada());

        await ChangeAsync(cut.Find(BirthBox), typed);

        cut.Find(BirthBox).GetAttribute("value").Should().Be(shown);
        await Save(cut);
        var dto = _submitted.Should().ContainSingle().Subject;
        dto.BirthDate.Should().Be(DateOnly.Parse(date));
        dto.BirthDatePrecision.Should().Be(p);
    }

    [Fact]
    public async Task SomethingUnreadable_SaysSo_StaysInTheBox_AndBlocksTheSave()
    {
        var cut = Render(Ada(new(1970, 5, 6), DatePrecision.Day));

        await ChangeAsync(cut.Find(BirthBox), "the 20s");
        await Save(cut);

        _submitted.Should().BeEmpty("the old date must not be saved as if it were what was typed");
        cut.Markup.Should().Contain("For a decade");
        cut.Find(BirthBox).GetAttribute("value").Should().Be("the 20s");
    }

    [Fact]
    public async Task AnOlderDateLeftAlone_IsSavedExactlyAsItWas()
    {
        var cut = Render(Ada(new(1948, 1, 1)));
        cut.Find(BirthBox).GetAttribute("value").Should().Be("1948");

        await ChangeAsync(cut.Find(BirthBox), "1948");
        await Save(cut);

        _submitted.Should().ContainSingle().Which.BirthDatePrecision.Should().Be(DatePrecision.Unspecified);
    }

    [Fact]
    public async Task ClearingTheBox_ClearsTheDate()
    {
        var cut = Render(Ada(new(1948, 1, 1), DatePrecision.Year));

        await ChangeAsync(cut.Find(BirthBox), "");
        await Save(cut);

        var dto = _submitted.Should().ContainSingle().Subject;
        dto.BirthDate.Should().BeNull();
        dto.BirthDatePrecision.Should().Be(DatePrecision.Unspecified);
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task ARefusedSave_KeepsWhatWasTyped()
    {
        // The page re-renders after a refusal, which used to put every field back.
        var initial = Ada();
        var cut = Render(initial);
        await ChangeAsync(cut.Find(BirthBox), "about 1970");

        cut.SetParametersAndRender(p => p.Add(x => x.Initial, initial));

        cut.Find(BirthBox).GetAttribute("value").Should().Be("about 1970");
    }
}
