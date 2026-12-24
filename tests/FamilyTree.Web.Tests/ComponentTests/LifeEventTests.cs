using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// The "Life" list, its dialog and "On this day" (2026-12-24).
public class LifeEventTests : ComponentTestBase
{
    private readonly PersonDto _ann = new()
    {
        Id = Guid.NewGuid(), FirstName = "Ann", LastName = "Small", Gender = Gender.Female, BirthPlace = "Vilna",
        BirthDate = new(1920, 1, 1), BirthDatePrecision = DatePrecision.Year,
        DeathDate = new(1990, 1, 1), DeathDatePrecision = DatePrecision.Year,
    };
    private readonly PersonDto _bob = new() { Id = Guid.NewGuid(), FirstName = "Bob", LastName = "Small", BirthDate = new(1960, 5, 5), Gender = Gender.Male };

    private static KnownDate Year(int y) => new(new(y, 1, 1), DatePrecision.Year);

    [Fact]
    public void ALife_ReadsInOrder_WithDeathAfterThatYearsEvents_AndUndatedLast()
    {
        _ann.Marriages = [new(_bob.Id, Year(1945), true)];
        LifeEventDto[] events =
        [
            new() { Type = LifeEventType.Other, Title = "Learned to swim", PersonIds = [_ann.Id] },
            new() { Type = LifeEventType.Move, When = new(new(1990, 6, 1), DatePrecision.Month), Place = "Boston", PersonIds = [_ann.Id, _bob.Id] },
            new() { Type = LifeEventType.BarBatMitzvah, When = Year(1933), PersonIds = [_ann.Id] },
            new() { Type = LifeEventType.Work, When = Year(1941), Until = Year(1944), PersonIds = [_ann.Id] },
        ];

        var life = LifeStory.For(_ann, events, [_ann, _bob]);

        life.Select(l => $"{l.Dates}|{l.Title}|{l.Place}|{l.With}").Should().Equal(
            "1920|Born|Vilna|", "1933|Bat mitzvah||", "1941 – 1944|Work||", "1945|Married Bob Small||",
            "Jun 1990|Moved|Boston|Bob Small", "1990|Died||", "|Learned to swim||");
    }

    [Fact]
    public void OnThisDay_SaysGraduationsAndMitzvahsOfTheLiving_AndNothingElse()
    {
        var today = new DateOnly(2026, 12, 24);
        var day = new KnownDate(new(1976, 12, 24), DatePrecision.Day);
        var events = Enum.GetValues<LifeEventType>()
            .Select(t => new LifeEventDto { Type = t, Title = "War", When = day, PersonIds = [_ann.Id, _bob.Id] })
            .Append(new LifeEventDto { Type = LifeEventType.Graduation, When = new(new(1976, 12, 1), DatePrecision.Month), PersonIds = [_bob.Id] });

        OnThisDay.For([_ann, _bob], today, events).Select(l => l.Text).Should().Equal(
            "Bob Small graduated 50 years ago today.", "Bob Small's bar mitzvah was 50 years ago today.");
    }

    [Fact]
    public void ThePanel_OffersEditOnlyOnEventsTheViewerMayChange()
    {
        Services.AddSingleton<IMediumService>(new FakeMediumService());
        Services.AddSingleton<IStoryService>(new FakeStoryService());
        LifeEvents.Events.AddRange(
        [
            new() { Type = LifeEventType.Move, Title = "Mine", PersonIds = [_ann.Id], CanChange = true },
            new() { Type = LifeEventType.Move, Title = "Theirs", PersonIds = [_ann.Id] },
        ]);
        RenderComponent<MudPopoverProvider>();

        var cut = RenderComponent<PersonDetailDrawer>(p => p.Add(x => x.Person, _ann).Add(x => x.AllPeople, [_ann, _bob]));

        cut.WaitForAssertion(() => cut.Find(".ft-life-list").TextContent.Should().Contain("Mine").And.Contain("Theirs").And.Contain("Born"));
        cut.FindAll(".ft-life-list button").Select(b => b.GetAttribute("aria-label")).Should().Equal("Edit Mine");
    }

    private async Task<IRenderedComponent<MudDialogProvider>> OpenAsync(LifeEventDto? existing = null)
    {
        RenderComponent<MudPopoverProvider>();
        var host = RenderComponent<MudDialogProvider>();
        var parameters = new DialogParameters<LifeEventDialog> { { d => d.Person, _ann }, { d => d.People, [_ann, _bob] }, { d => d.Existing, existing } };
        await host.InvokeAsync(() => Services.GetRequiredService<IDialogService>().ShowAsync<LifeEventDialog>("Event", parameters));
        return host;
    }

    private Task PressAsync(IRenderedComponent<MudDialogProvider> host, string button) =>
        ClickAsync(host.FindAll("button").Last(b => b.TextContent.Trim() == button));

    [Fact]
    public async Task AnUnlikelyDate_IsAskedAbout_AndASecondPressSaves()
    {
        var host = await OpenAsync();
        await ChangeAsync(host.Find("input[aria-label='Event date']"), "1995");
        await PressAsync(host, "Save");
        LifeEvents.Saved.Should().BeEmpty();
        host.Markup.Should().Contain("after Ann Small died");

        await PressAsync(host, "Save anyway");
        LifeEvents.Saved.Should().ContainSingle().Which.Dto.When.Should().Be(Year(1995));
    }

    [Theory]
    [InlineData("1900", "before Ann Small was born")]
    [InlineData("a while back", "Try 1920")]
    public async Task AnImpossibleOrUnreadableDate_IsNotSaved(string typed, string message)
    {
        var host = await OpenAsync();
        await ChangeAsync(host.Find("input[aria-label='Event date']"), typed);
        await PressAsync(host, "Save");
        await PressAsync(host, "Save");

        LifeEvents.Saved.Should().BeEmpty();
        host.Markup.Should().Contain(message);
    }

    [Fact]
    public async Task Editing_KeepsEverythingNotTouched()
    {
        var e = new LifeEventDto
        {
            Id = Guid.NewGuid(), Type = LifeEventType.Work, Title = "Bakery", When = Year(1941), Until = Year(1944),
            Place = "Boston", Notes = "Rye", PersonIds = [_ann.Id, _bob.Id], CanChange = true,
        };
        var host = await OpenAsync(e);
        await PressAsync(host, "Save");   // Bob wasn't born yet: refused, as the rules check everyone in it
        LifeEvents.Saved.Should().BeEmpty();

        _bob.BirthDate = new(1915, 5, 5);
        await PressAsync(host, "Save");

        var (id, dto) = LifeEvents.Saved.Should().ContainSingle().Subject;
        id.Should().Be(e.Id);
        dto.Should().BeEquivalentTo(new LifeEventUpsertDto
        {
            Type = e.Type, Title = e.Title, When = e.When, Until = e.Until, Place = e.Place, Notes = e.Notes, PersonIds = e.PersonIds,
        });
    }

    [Fact]
    public async Task Delete_AsksFirst()
    {
        var e = new LifeEventDto { Id = Guid.NewGuid(), Type = LifeEventType.Move, PersonIds = [_ann.Id], CanChange = true };
        var host = await OpenAsync(e);
        // Not awaited: the handler finishes only when the question is answered.
        var deleting = host.FindAll("button").Last(b => b.TextContent.Trim() == "Delete").ClickAsync(new MouseEventArgs());
        host.WaitForAssertion(() => host.Markup.Should().Contain("Delete this event?"));
        LifeEvents.Deleted.Should().BeEmpty();

        await PressAsync(host, "Delete");
        await deleting;
        LifeEvents.Deleted.Should().Equal(e.Id);
    }
}
