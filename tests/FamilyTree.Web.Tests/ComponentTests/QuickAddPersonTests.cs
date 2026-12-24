using Bunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// "Add someone new" from a dropdown (2026-12-24). The flows themselves are walked in a browser by
// StoryPagesTests in the E2E project.
public class QuickAddPersonTests : ComponentTestBase
{
    private readonly FakePersonService _service = new();

    [Fact]
    public async Task Drafts_SaveOnlyThoseStillNamed_AndNobodyTwice()
    {
        var drafts = new PersonDrafts();
        var noah = drafts.Add(new() { FirstName = "Noah", LastName = "Bloom" });
        drafts.Add(new() { FirstName = "Ben", LastName = "Bloom" });
        var swapped = new Dictionary<Guid, Guid>();

        (await drafts.SaveAsync(_service, [noah.Id], swapped.Add)).Should().BeNull();
        (await drafts.SaveAsync(_service, [noah.Id, swapped[noah.Id]], swapped.Add)).Should().BeNull();

        _service.Created.Should().ContainSingle().Which.FirstName.Should().Be("Noah");
        drafts.People.Should().Contain(p => p.Id == swapped[noah.Id]);
        drafts.IsUnsaved(swapped[noah.Id]).Should().BeFalse();
    }

    [Fact]
    public async Task Drafts_ARefusalNamesThePerson_AndCanBeTriedAgain()
    {
        var drafts = new PersonDrafts();
        var noah = drafts.Add(new() { FirstName = "Noah", LastName = "Bloom" });
        _service.RefuseCreate = "Not today.";

        (await drafts.SaveAsync(_service, [noah.Id], (_, _) => { })).Should().Be("Noah Bloom couldn't be added. Not today.");
        drafts.IsUnsaved(noah.Id).Should().BeTrue();
        _service.RefuseCreate = null;
        (await drafts.SaveAsync(_service, [noah.Id], (_, _) => { })).Should().BeNull();
    }

    private async Task<(IRenderedComponent<MudDialogProvider> Provider, Task<DialogResult?> Result)> OpenAsync(string first, string last, params PersonDto[] everyone)
    {
        var provider = RenderComponent<MudDialogProvider>();
        RenderComponent<MudPopoverProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        var reference = await provider.InvokeAsync(() => dialogs.ShowAsync<QuickAddPersonDialog>("Add someone new", new DialogParameters<QuickAddPersonDialog>
        {
            { d => d.FirstName, first }, { d => d.LastName, last }, { d => d.Everyone, everyone },
        }));
        return (provider, reference.Result);
    }

    private Task PressAsync(IRenderedComponent<MudDialogProvider> provider, string text) =>
        ClickAsync(provider.FindAll("button").First(b => b.TextContent.Trim().StartsWith(text)));

    // "Victor" for "Viktor" (2026-12-24): one person must not end up on the tree twice.
    [Fact]
    public async Task ANameLikeOneOnTheTree_AsksFirst_AndCanUseThem()
    {
        var viktor = new PersonDto { Id = Guid.NewGuid(), FirstName = "Viktor", LastName = "Stone", BirthDate = new(1931, 1, 1) };
        var (provider, result) = await OpenAsync("Victor", "Stone", viktor);

        await PressAsync(provider, "Add");
        result.IsCompleted.Should().BeFalse();
        await PressAsync(provider, "Viktor Stone, born 1931");

        (await result)!.Data.Should().BeSameAs(viktor);
    }

    [Fact]
    public async Task ASecondPress_AddsSomeoneNew()
    {
        var (provider, result) = await OpenAsync("Victor", "Stone", new PersonDto { Id = Guid.NewGuid(), FirstName = "Viktor", LastName = "Stone" });

        await PressAsync(provider, "Add");
        await PressAsync(provider, "No, add someone new");

        (await result)!.Data.Should().BeOfType<PersonUpsertDto>().Which.FirstName.Should().Be("Victor");
    }

    [Fact]
    public async Task ALastNameIsNeeded()
    {
        var (provider, result) = await OpenAsync("Noah", "");

        await PressAsync(provider, "Add");

        result.IsCompleted.Should().BeFalse();
        provider.Markup.Should().Contain("Add a first and last name.");
    }
}
