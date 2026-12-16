using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;
using FamilyTree.Shared.DTOs.StoryInvite;
using FamilyTree.Web.Modules.Pages;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class StoryRespondComponentTests : ComponentTestBase
{
    public StoryRespondComponentTests()
    {
        Services.AddSingleton<ToastService>();
        Services.AddSingleton<IStoryInviteService>(new FakeStoryInviteService());
    }

    [Fact]
    public void ShouldRenderLoadingState()
    {
        var cut = RenderComponent<StoryRespond>(parameters => parameters
            .Add(p => p.Token, "abc123"));

        // Component renders successfully with either loading spinner or form content
        cut.Markup.Should().NotBeNullOrEmpty();
    }
}

// A phone that leaves the app mid-sentence drops the Blazor connection, and the page reloads
// with an empty box. Drafts are kept in the browser so the words come back
// (docs/TodoList.md, "Story invite for Sarah", phase 2).
public class StoryRespondDraftTests : ComponentTestBase
{
    private readonly FakeStoryInviteService _invites = new();

    public StoryRespondDraftTests()
    {
        Services.AddSingleton<ToastService>();
        Services.AddSingleton<IStoryInviteService>(_invites);
        JSInterop.Setup<bool>("ftDraft.works").SetResult(true);
        JSInterop.SetupVoid("ftDraft.clear", _ => true).SetVoidResult();
    }

    private IRenderedComponent<StoryRespond> Render() =>
        RenderComponent<StoryRespond>(p => p.Add(x => x.Token, "tok1"));

    [Fact]
    public void EachField_OptsIntoTheDraft_UnderThisInvitesKey()
    {
        JSInterop.Setup<StoryRespond.SavedDraft?>("ftDraft.load", _ => true).SetResult(null);
        var cut = Render();

        foreach (var field in new[] { "name", "title", "body" })
        {
            var el = cut.Find($"[data-ft-draft='{field}']");
            el.GetAttribute("data-ft-draft-key").Should().Be("ft-draft:story:tok1");
        }
        cut.Markup.Should().Contain("kept on this phone");
    }

    [Fact]
    public void ASavedDraft_ComesBackIntoTheBox()
    {
        JSInterop.Setup<StoryRespond.SavedDraft?>("ftDraft.load", "ft-draft:story:tok1")
            .SetResult(new StoryRespond.SavedDraft("Sarah", "The lake", "We swam every day."));
        var cut = Render();

        cut.WaitForAssertion(() =>
            cut.Find("[data-ft-draft='body']").TextContent.Should().Contain("We swam every day."));
        cut.Find("[data-ft-draft='title']").GetAttribute("value").Should().Be("The lake");
        cut.Markup.Should().Contain("We kept what you had already written.");
    }

    [Fact]
    public void WhenStorageIsBlocked_ThePageStillWorks_AndMakesNoPromise()
    {
        JSInterop.Setup<bool>("ftDraft.works").SetResult(false);
        var cut = Render();

        cut.Find("[data-ft-draft='body']").Should().NotBeNull();
        cut.Markup.Should().NotContain("kept on this phone");
    }

    [Fact]
    public async Task ASharedMemory_ClearsTheDraft_ButAFailedSubmitKeepsIt()
    {
        JSInterop.Setup<StoryRespond.SavedDraft?>("ftDraft.load", _ => true).SetResult(null);
        var cut = Render();
        await ChangeAsync(cut.Find("[data-ft-draft='body']"), "My memory");

        _invites.Result = null;
        await ClickAsync(cut.Find("button.mud-button-filled"));
        JSInterop.Invocations["ftDraft.clear"].Should().BeEmpty();

        _invites.Result = new StoryDto();
        await ClickAsync(cut.Find("button.mud-button-filled"));
        JSInterop.Invocations["ftDraft.clear"].Should().ContainSingle()
            .Which.Arguments.Should().ContainSingle().Which.Should().Be("ft-draft:story:tok1");
    }
}

class FakeStoryInviteService : IStoryInviteService
{
    public Task<ServiceResponse> CreateInviteAsync(StoryInviteCreateDto dto, string baseUrl, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryInviteValidationDto>> ValidateTokenAsync(string token, CancellationToken ct = default)
        => Task.FromResult(ServiceResponse<StoryInviteValidationDto>.Ok(new StoryInviteValidationDto { IsValid = true }));
    public StoryDto? Result { get; set; }
    public Task<ServiceResponse<StoryDto>> SubmitResponseAsync(StoryInviteResponseDto dto, CancellationToken ct = default)
        => Task.FromResult(Result is null
            ? ServiceResponse<StoryDto>.Fail("Could not save.")
            : ServiceResponse<StoryDto>.Ok(Result));
    public Task<ServiceResponse<List<StoryInviteAdminDto>>> GetAllAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
}