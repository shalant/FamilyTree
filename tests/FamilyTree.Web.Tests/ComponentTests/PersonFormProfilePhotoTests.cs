using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Medium;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Found live 2026-12-14: uploads were stored at once but the profile choice waited for a Save
// button far down the form, while the card already said "Profile photo is set".
public class PersonFormProfilePhotoTests : ComponentTestBase
{
    private static readonly MediumDto First = Photo("first");
    private static readonly MediumDto Second = Photo("second");

    public PersonFormProfilePhotoTests()
    {
        Services.AddSingleton<IMediumService>(new TwoPhotosMediumService());
        RenderComponent<MudPopoverProvider>(); // the form's date pickers and gender list need it
    }

    private static MediumDto Photo(string name) =>
        new() { Id = Guid.NewGuid(), Type = "photo", FileName = $"{name}.jpg", Url = $"/media/{name}.jpg" };

    [Fact]
    [Trait("Category", "Regression")]
    public async Task UseAsProfile_SavesAtOnce()
    {
        var saved = new List<Guid>();
        var initial = new PersonUpsertDto { FirstName = "Rose", LastName = "Small" };
        var cut = RenderComponent<PersonForm>(p => p
            .Add(f => f.EditingId, Guid.NewGuid())
            .Add(f => f.Initial, initial)
            .Add(f => f.SaveProfilePhoto, id => { saved.Add(id); return Task.FromResult(ServiceResponse.Ok()); }));

        await ClickAsync(cut.FindAll("button.ft-photo-tile__action--primary")[1]);

        saved.Should().Equal(Second.Id);
        initial.ProfilePhotoUrl.Should().Be(Second.Url);
        cut.Markup.Should().Contain("Profile photo is set");
    }

    [Fact]
    public async Task UseAsProfile_DoesNotClaimItIsSet_WhenTheSaveIsRefused()
    {
        var cut = RenderComponent<PersonForm>(p => p
            .Add(f => f.EditingId, Guid.NewGuid())
            .Add(f => f.SaveProfilePhoto, _ => Task.FromResult(ServiceResponse.Fail("Not allowed."))));

        await ClickAsync(cut.FindAll("button.ft-photo-tile__action--primary")[0]);

        cut.Markup.Should().NotContain("Profile photo is set");
        cut.Markup.Should().Contain("Not allowed.");
    }

    private sealed class TwoPhotosMediumService : NoPhotosMediumService, IMediumService
    {
        Task<ServiceResponse<List<MediumDto>>> IMediumService.GetByPersonIdAsync(Guid personId, CancellationToken ct)
            => Task.FromResult(ServiceResponse<List<MediumDto>>.Ok([First, Second]));
    }
}
