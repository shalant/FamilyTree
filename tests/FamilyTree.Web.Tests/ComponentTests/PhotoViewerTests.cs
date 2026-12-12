using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Dialogs;
using FamilyTree.Web.Modules.Pages;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Clicking a photo opens a larger, uncropped view of it (2026-12-11). The tiles are square
// crops, so before this a family member could never see a whole photo.
public class PhotoViewerTests : ComponentTestBase
{
    private static readonly Guid PersonId = Guid.NewGuid();

    [Fact]
    public async Task ClickingAPhotoOnThePhotosPage_OpensItLarger()
    {
        Services.AddSingleton<IPersonService>(new FakePersonServiceForMedia(
            new PersonDto { Id = PersonId, FirstName = "Ada", LastName = "Arden" }));
        Services.AddSingleton<IMediumService>(new FakeMediumServiceForMedia());
        var provider = RenderComponent<MudDialogProvider>();
        RenderComponent<MudPopoverProvider>();
        var cut = RenderComponent<PersonMedia>(p => p.Add(x => x.Id, PersonId));

        var open = cut.Find(".ft-photo-open");
        open.GetAttribute("aria-label").Should().StartWith("View larger: ");
        await ClickAsync(open);

        provider.Find(".ft-photo-viewer__img").GetAttribute("src").Should().Be("/media/photo.jpg");
    }

    private async Task<IRenderedComponent<MudDialogProvider>> OpenViewerAsync(int startIndex)
    {
        var provider = RenderComponent<MudDialogProvider>();
        RenderComponent<MudPopoverProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        var parameters = new DialogParameters<PhotoViewerDialog>
        {
            { d => d.Photos, new List<PhotoViewerDialog.PhotoViewItem>
                {
                    new("/media/a.jpg", "First"),
                    new("/media/b.jpg", null),
                    new("/media/c.jpg", "Third"),
                } },
            { d => d.StartIndex, startIndex },
        };
        await provider.InvokeAsync(() => dialogs.ShowAsync<PhotoViewerDialog>("", parameters));
        return provider;
    }

    [Fact]
    public async Task Viewer_ShowsTheChosenPhotoWithItsCaption_AndCountsThem()
    {
        var provider = await OpenViewerAsync(startIndex: 2);

        provider.Find(".ft-photo-viewer__img").GetAttribute("src").Should().Be("/media/c.jpg");
        provider.Find(".ft-photo-viewer__caption").TextContent.Should().Be("Third");
        provider.Find(".ft-photo-viewer__count").TextContent.Should().Be("3 of 3");
    }

    [Fact]
    public async Task Viewer_NextAndPrevious_WrapAround()
    {
        var provider = await OpenViewerAsync(startIndex: 2);

        await ClickAsync(provider.FindAll("button").First(b => b.TextContent.Trim() == "Next"));
        provider.Find(".ft-photo-viewer__img").GetAttribute("src").Should().Be("/media/a.jpg");

        await ClickAsync(provider.FindAll("button").First(b => b.TextContent.Trim() == "Previous"));
        provider.Find(".ft-photo-viewer__img").GetAttribute("src").Should().Be("/media/c.jpg");
    }

    [Fact]
    public async Task Viewer_ArrowKeysStepThroughPhotos_AndAPhotoWithoutACaptionShowsNone()
    {
        var provider = await OpenViewerAsync(startIndex: 0);

        await provider.InvokeAsync(() => provider.Find(".ft-photo-viewer").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "ArrowRight" }));

        provider.Find(".ft-photo-viewer__img").GetAttribute("src").Should().Be("/media/b.jpg");
        provider.FindAll(".ft-photo-viewer__caption").Should().BeEmpty();
    }

    [Fact]
    public async Task Viewer_WithOnePhoto_HasNoPreviousOrNext()
    {
        var provider = RenderComponent<MudDialogProvider>();
        RenderComponent<MudPopoverProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        var parameters = new DialogParameters<PhotoViewerDialog>
        {
            { d => d.Photos, new List<PhotoViewerDialog.PhotoViewItem> { new("/media/a.jpg", null) } },
        };
        await provider.InvokeAsync(() => dialogs.ShowAsync<PhotoViewerDialog>("", parameters));

        provider.FindAll("button").Select(b => b.TextContent.Trim()).Should().NotContain(new[] { "Next", "Previous" });
        provider.FindAll("button").Should().Contain(b => b.TextContent.Trim() == "Close");
    }
}
