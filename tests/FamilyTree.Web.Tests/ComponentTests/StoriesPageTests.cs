using Bunit;
using FamilyTree.Shared.DTOs.StoryInvite;
using FamilyTree.Web.Modules.Admin.Components;
using FamilyTree.Web.Services;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;
using FamilyTree.Web.Modules.Pages;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// UX/UI review #8 (docs/uxui/, 2026-11-17): with no stories the page showed two identical
// "Add story" buttons (the header's and the empty card's) inside a frosted-glass card.
// The empty card now holds the page's one action, in the same card style as the stories.
public class StoriesPageTests : ComponentTestBase
{
    private readonly FakeStoryService _stories = new();
    private readonly FakePersonService _people = new();

    public StoriesPageTests()
    {
        Services.AddSingleton<IPersonService>(_people);
        Services.AddSingleton<IStoryService>(_stories);
        Services.AddSingleton<IStoryInviteService>(new NoInvites());
        RenderComponent<MudPopoverProvider>();
    }

    [Fact]
    public void NoStories_OffersOneAddAction_InsideTheEmptyCard()
    {
        var cut = RenderComponent<Stories>();

        cut.Markup.Should().Contain("No stories yet");
        var buttons = cut.FindAll("button").Where(b => b.TextContent.Contains("story", StringComparison.OrdinalIgnoreCase)).ToList();
        buttons.Should().ContainSingle("the header button is hidden while the empty card offers the action");
        cut.Find(".ft-stories-empty").QuerySelector("button").Should().NotBeNull();
        cut.Markup.Should().NotContain("backdrop-filter");
    }

    [Fact]
    public void WithStories_ShowsTheHeaderAddButton_AndNoEmptyCard()
    {
        _stories.Approved.Add(new StoryDto { Id = Guid.NewGuid(), Title = "Arriving Too Early", Body = "One day", CreatedAt = DateTime.UtcNow });

        var cut = RenderComponent<Stories>();

        cut.FindAll(".ft-stories-empty").Should().BeEmpty();
        cut.FindAll("button").Should().ContainSingle(b => b.TextContent.Contains("Add story"));
    }

    [Fact]
    public void EachStory_LinksToItsOwnPage()
    {
        var story = new StoryDto { Id = Guid.NewGuid(), Title = "The red bicycle", Body = "It had no brakes", UnlinkedPersonName = "Victor" };
        _stories.Approved.Add(story);

        var card = RenderComponent<Stories>().Find("a.ft-story-card");

        card.GetAttribute("href").Should().Be($"/stories/{story.Id}");
        card.TextContent.Should().Contain("The red bicycle").And.Contain("About Victor");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StoryPage_OffersEditing_OnlyToWhoeverWroteIt(bool wroteIt)
    {
        CurrentUser.UserId = Guid.NewGuid();
        var story = new StoryDto { Id = Guid.NewGuid(), Title = "The red bicycle", Body = "It had no brakes", AuthorId = wroteIt ? CurrentUser.UserId : Guid.NewGuid() };
        _stories.Approved.Add(story);

        var cut = RenderComponent<StoryDetail>(p => p.Add(d => d.Id, story.Id));

        cut.Find("h1").TextContent.Should().Be("The red bicycle");
        cut.FindAll("button").Any(b => b.TextContent.Contains("Edit story")).Should().Be(wroteIt);
    }

    private static PersonDto Person(string first, string last, string? maiden = null) =>
        new() { Id = Guid.NewGuid(), FirstName = first, LastName = last, MaidenName = maiden };

    [Fact]
    public void NamesInTheText_AreMatchedWhole_AndOnlyWhenThereIsNoDoubt()
    {
        var ann = Person("Ann", "Lee", "Park");
        var sam = Person("Sam", "Lee");
        var otherSam = Person("Sam", "Stone");

        var runs = StoryWords.WithNames("Ann Lee, born Ann Park, met Annie. Ann's friend Sam was Sam Stone.", [ann, sam, otherSam]).ToList();

        runs.Where(r => r.Person is not null).Select(r => (r.Text, r.Person!.Id)).Should().Equal(
            ("Ann Lee", ann.Id), ("Ann Park", ann.Id), ("Ann", ann.Id), ("Sam Stone", otherSam.Id));
        string.Concat(runs.Select(r => r.Text)).Should().Be("Ann Lee, born Ann Park, met Annie. Ann's friend Sam was Sam Stone.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoryPage_TagsSomeone_AndLinksTheirName(bool wroteIt)
    {
        CurrentUser.UserId = Guid.NewGuid();
        var rose = Person("Rose", "Garden");
        var nina = Person("Nina", "Stone");
        _people.OnTheTree = [rose, nina];
        var story = new StoryDto
        {
            Id = Guid.NewGuid(), Title = "Across the lake", Body = "Rose rowed. <b>Nina</b> watched.",
            PersonId = rose.Id, AuthorId = wroteIt ? CurrentUser.UserId : Guid.NewGuid(),
        };
        _stories.Approved.Add(story);
        var cut = RenderComponent<StoryDetail>(p => p.Add(d => d.Id, story.Id));
        cut.Find(".ft-story-body a").GetAttribute("href").Should().Be($"/?view={rose.Id}");

        if (!wroteIt)
        {
            cut.FindAll(".ft-story-tag-button").Should().BeEmpty();
            return;
        }
        await ClickAsync(cut.Find(".ft-story-tag-button"));
        var picker = cut.FindComponent<PersonPicker>();
        await cut.InvokeAsync(() => picker.Instance.OnPicked.InvokeAsync(nina));

        _stories.Updated.Should().ContainSingle().Which.AlsoAboutIds.Should().Equal(nina.Id);
        _stories.Updated[0].Body.Should().Be(story.Body);
        cut.FindAll(".ft-story-body a").Select(a => a.TextContent).Should().Equal("Rose", "Nina");
        cut.FindAll(".ft-story-body b").Should().BeEmpty("story text is never markup");
    }

    [Fact]
    public async Task AdminStories_AddsSomeoneNew_AndChoosesThemForTheStory()
    {
        _stories.Unlinked.Add(new StoryDto { Id = Guid.NewGuid(), Title = "The red bicycle", Body = "It had no brakes", UnlinkedPersonName = "Bill Small" });
        var dialogs = RenderComponent<MudDialogProvider>();
        var cut = RenderComponent<StoriesTab>();
        var box = cut.FindComponent<MudAutocomplete<PersonDto>>();

        var choosing = cut.InvokeAsync(() => box.Instance.ValueChanged.InvokeAsync(new PersonDto { Id = Guid.Empty }));
        await ClickAsync(dialogs.FindAll("button").First(b => b.TextContent.Trim() == "Add"));
        await choosing;

        _people.Created.Should().ContainSingle().Which.LastName.Should().Be("Small");
        cut.Find("button[aria-label='Link story to person']").HasAttribute("disabled").Should().BeFalse();
    }

    private sealed class NoInvites : IStoryInviteService
    {
        public Task<ServiceResponse<List<StoryInviteAdminDto>>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult(ServiceResponse<List<StoryInviteAdminDto>>.Ok([]));
        public Task<ServiceResponse> CreateInviteAsync(StoryInviteCreateDto dto, string baseUrl, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryInviteValidationDto>> ValidateTokenAsync(string token, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryDto>> SubmitResponseAsync(StoryInviteResponseDto dto, CancellationToken ct = default) => throw new NotImplementedException();
    }

    // Found live 2026-12-24: the people tagged so far vanished when the person above was taken off
    // or "not in the tree yet" was ticked.
    [Fact]
    [Trait("Category", "Regression")]
    public async Task StoryForm_KeepsTheTagsOnScreen_AndSaysWhenTheyCantBeKept()
    {
        var rose = Person("Rose", "Garden");
        var nina = Person("Nina", "Stone");
        var dialogs = RenderComponent<MudDialogProvider>();
        var service = Services.GetRequiredService<IDialogService>();
        await dialogs.InvokeAsync(() => service.ShowAsync<StoryFormDialog>("Add", new DialogParameters<StoryFormDialog>
        {
            { d => d.AllPeople, [rose, nina] },
        }));
        PersonPicker Picker(string label) => dialogs.FindComponents<PersonPicker>().Single(p => p.Instance.Label.StartsWith(label)).Instance;
        await dialogs.InvokeAsync(() => Picker("Anyone else").OnPicked.InvokeAsync(nina));
        dialogs.Markup.Should().Contain("Nina Stone");

        await dialogs.Find("input[type=checkbox]").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true });

        dialogs.Markup.Should().Contain("Nina Stone").And.Contain("Others can be tagged only when");
    }

    [Fact]
    public void StoryPage_ForAStoryThatIsGone_SaysSo()
    {
        var cut = RenderComponent<StoryDetail>(p => p.Add(d => d.Id, Guid.NewGuid()));

        cut.Markup.Should().Contain("isn't here any more");
        cut.Find("a[href='/stories']").Should().NotBeNull();
    }

    private sealed class FakeStoryService : IStoryService
    {
        public List<StoryDto> Approved { get; } = [];

        public Task<ServiceResponse<List<Guid>>> GetPersonIdsWithStoriesAsync(CancellationToken ct = default)
            => Task.FromResult(ServiceResponse<List<Guid>>.Ok([]));
        public Task<ServiceResponse<StoryDto>> GetApprovedAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Approved.FirstOrDefault(s => s.Id == id) is { } story
                ? ServiceResponse<StoryDto>.Ok(story)
                : ServiceResponse<StoryDto>.Fail("That story isn't here any more."));
        public Task<ServiceResponse<List<StoryDto>>> GetAllApprovedAsync(CancellationToken ct = default)
            => Task.FromResult(ServiceResponse<List<StoryDto>>.Ok(Approved));

        public Task<ServiceResponse<List<StoryDto>>> GetByPersonAsync(Guid personId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<List<StoryDto>>> GetAllAsync(CancellationToken ct = default) => Task.FromResult(ServiceResponse<List<StoryDto>>.Ok([]));
        public Task<ServiceResponse<StoryDto>> CreateAsync(StoryUpsertDto dto, CancellationToken ct = default) => throw new NotImplementedException();
        public List<StoryUpsertDto> Updated { get; } = [];
        public Task<ServiceResponse<StoryDto>> UpdateAsync(Guid id, StoryUpsertDto dto, CancellationToken ct = default)
        {
            Updated.Add(dto);
            var story = Approved.First(s => s.Id == id);
            story.AlsoAboutIds = dto.AlsoAboutIds ?? story.AlsoAboutIds;
            return Task.FromResult(ServiceResponse<StoryDto>.Ok(story));
        }
        public Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
        public List<StoryDto> Unlinked { get; } = [];
        public Task<ServiceResponse<List<StoryDto>>> GetUnlinkedAsync(CancellationToken ct = default) => Task.FromResult(ServiceResponse<List<StoryDto>>.Ok(Unlinked));
        public Task<ServiceResponse<List<StoryDto>>> GetByAuthorEmailAsync(string email, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryDto?>> GetPendingLinkingSubjectAsync(string email, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryDto>> LinkToPersonAsync(Guid storyId, Guid personId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryDto>> ApproveAsync(Guid storyId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<StoryDto>> SetHiddenAsync(Guid storyId, bool hidden, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse> MoveAsync(Guid storyId, int direction, CancellationToken ct = default) => throw new NotImplementedException();
    }
}
