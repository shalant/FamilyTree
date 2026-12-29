using Bunit;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;
using FamilyTree.Web.Modules.Pages;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Regression for a bug found live during the Golden-Path Walkthrough (docs/TodoList.md,
// 2026-09-07): Register.razor's "Welcome! Your memory has been saved" toast fired for
// ANY invite, not just a story-follow-up ("Willa scenario") one — a plain account invite
// wrongly told a brand-new user their memory had been saved when no memory existed yet.
// The fix gates the toast on _storySubjectName != null (Register.razor:274), which is
// only populated when StoryService.GetPendingLinkingSubjectAsync finds a pending story.
public class RegisterToastTests : ComponentTestBase
{
    private static readonly Guid InviteId = Guid.NewGuid();

    private FakeAuthService _authService = null!;
    private FakeStoryServiceForRegister _storyService = null!;

    private void RegisterFakes(StoryDto? pendingStory)
    {
        _authService = new FakeAuthService
        {
            Invite = new UserInvite { Id = InviteId, Email = "family@example.com" }
        };
        _storyService = new FakeStoryServiceForRegister { PendingStory = pendingStory };

        Services.AddSingleton<IAuthService>(_authService);
        Services.AddSingleton<IStoryService>(_storyService);
    }

    // [SupplyParameterFromQuery] parameters can't be set directly via bUnit's parameter
    // builder — they're only populated by navigating the NavigationManager to a URI
    // containing the query string first (matching the pattern in CustomAppBarTests'
    // ?focus= regression test).
    private void NavigateWithInvite() =>
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo($"/register?invite={InviteId}");

    // 2026-11-15: the welcome message moved from a toast to the invite box on the page. On a phone
    // the fixed-bottom toast sat on top of the Create account button (the one action here), and
    // it stacked with the toast the story page carried over. A toast must not come back for it.
    [Fact]
    [Trait("Category", "Regression")]
    public void WelcomeNote_Shown_InsideThePage_WhenInviteHasPendingStory()
    {
        RegisterFakes(new StoryDto { Id = Guid.NewGuid(), UnlinkedPersonName = "Bill Small" });
        NavigateWithInvite();

        var cut = RenderComponent<Register>();

        cut.Markup.Should().Contain("Your memory has been saved");
        Services.GetRequiredService<ToastService>().Toasts.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void WelcomeNote_NotShown_WhenInviteHasNoPendingStory()
    {
        RegisterFakes(pendingStory: null);
        NavigateWithInvite();

        var cut = RenderComponent<Register>();

        cut.Markup.Should().NotContain("memory has been saved");
        cut.Markup.Should().Contain("You've been invited");
        Services.GetRequiredService<ToastService>().Toasts.Should().BeEmpty();
    }

    // UX/UI review P6 (2026-11-22): the invited address was printed in the Google hint and again
    // in the Email field, and a long one wrapped awkwardly twice on a 390px phone.
    [Fact]
    public void InvitedEmail_IsShownOnce_InTheEmailField()
    {
        RegisterFakes(pendingStory: null);
        NavigateWithInvite();

        var cut = RenderComponent<Register>();

        cut.Find(".auth-hint").TextContent.Should().NotContain("family@example.com");
        cut.Find("input[type=email]").GetAttribute("value").Should().Be("family@example.com");
    }

    // Found by Doug 2026-11-27 walking a "Who is this?" invite: the admin had already named the
    // person, yet sign-up showed empty name boxes.
    [Fact]
    [Trait("Category", "Regression")]
    public void NameFields_ArePrefilled_WhenTheInviteNamesAPerson()
    {
        RegisterFakes(pendingStory: null);
        _authService.Invite!.PersonId = Guid.NewGuid();
        _authService.InvitedName = new InvitedPersonName("Cousin", "Eisenberg");
        NavigateWithInvite();

        var cut = RenderComponent<Register>();

        var values = cut.FindAll("input").Select(i => i.GetAttribute("value")).ToList();
        values.Should().Contain("Cousin").And.Contain("Eisenberg");
    }
}

// Only ValidateInviteAsync/GetRegistrationMode are exercised by Register.razor's
// initialization path; everything else throws so an unstubbed call fails loudly.
class FakeAuthService : IAuthService
{
    public UserInvite? Invite { get; set; }
    public Guid? RegisteredUserId { get; set; }

    public string GetRegistrationMode() => "Open";
    public Task<ServiceResponse<UserInvite?>> ValidateInviteAsync(Guid inviteId)
        => Task.FromResult(ServiceResponse<UserInvite?>.Ok(Invite));

    public InvitedPersonName? InvitedName { get; set; }
    public Task<ServiceResponse<InvitedPersonName?>> GetInvitedPersonNameAsync(Guid inviteId)
        => Task.FromResult(ServiceResponse<InvitedPersonName?>.Ok(InvitedName));
    public InviteWelcome? Welcome { get; set; }
    public Task<ServiceResponse<InviteWelcome?>> GetInviteWelcomeAsync(Guid inviteId)
        => Task.FromResult(ServiceResponse<InviteWelcome?>.Ok(Welcome));

    public Task<ServiceResponse<Guid>> RegisterAsync(string firstName, string lastName, string email, string password, Guid? inviteId = null)
        => RegisteredUserId is { } id
            ? Task.FromResult(ServiceResponse<Guid>.Ok(id))
            : throw new NotImplementedException();
    public Task<ServiceResponse> LinkPersonAsync(Guid userId, Guid? personId)
        => throw new NotImplementedException();
    public Task<ServiceResponse<bool>> UserExistsAsync(string email)
        => throw new NotImplementedException();
    public Task<ServiceResponse<Guid>> RegisterExternalAsync(string email, string firstName, string lastName, bool emailVerified)
        => throw new NotImplementedException();
    // Set by UsersTabInviteTests; unset, an unstubbed call still throws.
    public Guid? CreatedInviteId { get; set; }
    public ServiceResponse? SendInviteEmailResult { get; set; }
    public List<(Guid InviteId, string BaseUrl)> EmailedInvites { get; } = [];

    public Task<ServiceResponse<Guid>> CreateInviteAsync(string email, Guid? personId = null)
        => CreatedInviteId is { } id
            ? Task.FromResult(ServiceResponse<Guid>.Ok(id))
            : throw new NotImplementedException();
    public Task<ServiceResponse> SendInviteEmailAsync(Guid inviteId, string baseUrl)
    {
        if (SendInviteEmailResult is null) throw new NotImplementedException();
        EmailedInvites.Add((inviteId, baseUrl));
        return Task.FromResult(SendInviteEmailResult);
    }
    public Task<ServiceResponse<Guid>> CreateInviteForStoryResponseAsync(string email, Guid? familyId)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<UserInvite>>> GetPendingInvitesAsync()
        => throw new NotImplementedException();
    public Task<ServiceResponse> CancelInviteAsync(Guid inviteId)
        => throw new NotImplementedException();
    public Guid? SavedFocus { get; private set; }
    public Task<ServiceResponse> SaveFocusPersonAsync(Guid userId, Guid? personId)
    {
        SavedFocus = personId;
        return Task.FromResult(ServiceResponse.Ok());
    }
    public Task<ServiceResponse<Guid?>> GetFocusPersonIdAsync(Guid userId)
        => throw new NotImplementedException();
    public Task<ServiceResponse> RequestPasswordResetAsync(string email, string? baseUrl = null)
        => throw new NotImplementedException();
    public Task<ServiceResponse<bool>> IsResetRequestValidAsync(Guid requestId)
        => throw new NotImplementedException();
    public Task<ServiceResponse> ResetPasswordAsync(Guid requestId, string newPassword)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<PasswordResetRequest>>> GetPendingResetRequestsAsync()
        => throw new NotImplementedException();
    public Task<ServiceResponse> DismissResetRequestAsync(Guid id)
        => throw new NotImplementedException();
    public Task<ServiceResponse<Guid?>> LinkUserToTreeAsync(Guid userId, Guid? personId, string? firstName, string? lastName, Guid? connectedPersonId = null, string? relationshipType = null)
        => LinkRefusal is { } why ? Task.FromResult(ServiceResponse<Guid?>.Fail(why)) : throw new NotImplementedException();
    public string? LinkRefusal { get; set; }
    public Task<ServiceResponse<Guid>> CreateUnlinkedPersonAsync(string? firstName, string? lastName, Guid connectedPersonId, string relationshipType, Guid createdByUserId)
        => throw new NotImplementedException();
    // People who already have an account (LinkToTreeModal hides them from "Who are you?").
    public HashSet<Guid> LinkedPersonIds { get; } = [];
    public Task<ServiceResponse<HashSet<Guid>>> GetLinkedPersonIdsAsync(IEnumerable<Guid> personIds)
        => Task.FromResult(ServiceResponse<HashSet<Guid>>.Ok([.. personIds.Where(LinkedPersonIds.Contains)]));
}

// Only GetPendingLinkingSubjectAsync is exercised by Register.razor's initialization
// path; everything else throws so an unstubbed call fails loudly. Named distinctly from
// PersonDetailDrawerTests' FakeStoryService (different interface subset, same file-local
// convention used throughout this test project).
class FakeStoryServiceForRegister : IStoryService
{
    public StoryDto? PendingStory { get; set; }

    public Task<ServiceResponse<StoryDto?>> GetPendingLinkingSubjectAsync(string email, CancellationToken ct = default)
        => Task.FromResult(ServiceResponse<StoryDto?>.Ok(PendingStory));

    public Task<ServiceResponse<List<StoryDto>>> GetByPersonAsync(Guid personId, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<Guid>>> GetPersonIdsWithStoriesAsync(CancellationToken ct = default)
        => Task.FromResult(ServiceResponse<List<Guid>>.Ok([]));
    public Task<ServiceResponse<StoryDto>> GetApprovedAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<ServiceResponse<List<StoryDto>>> GetAllApprovedAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<StoryDto>>> GetAllAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryDto>> CreateAsync(StoryUpsertDto dto, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryDto>> UpdateAsync(Guid id, StoryUpsertDto dto, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<StoryDto>>> GetUnlinkedAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<List<StoryDto>>> GetByAuthorEmailAsync(string email, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryDto>> LinkToPersonAsync(Guid storyId, Guid personId, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryDto>> ApproveAsync(Guid storyId, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse<StoryDto>> SetHiddenAsync(Guid storyId, bool hidden, CancellationToken ct = default)
        => throw new NotImplementedException();
    public Task<ServiceResponse> MoveAsync(Guid storyId, int direction, CancellationToken ct = default)
        => throw new NotImplementedException();
}
