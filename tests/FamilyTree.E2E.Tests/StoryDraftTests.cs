using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// The story page is Blazor Server, so a lost circuit used to reload it with an empty box.
// The words are now kept in the browser (ftDraft in ftUtils.js). bUnit can't run that
// script, so this drives a real browser against the real app, with the real CSP.
public class StoryDraftTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    private async Task<(IPage Page, string Token)> OpenInviteAsync()
    {
        var inviter = await Fixture.Seeder.CreateUserAsync($"inviter-{Guid.NewGuid():N}@example.com");
        var token = await Fixture.Seeder.CreateStoryInviteAsync(
            invitedEmail: $"recipient-{Guid.NewGuid():N}@example.com",
            invitedByUserId: inviter,
            unlinkedPersonName: "Bill Small");
        var page = await NewPageAsync();
        await page.GotoAsync($"{Fixture.BaseUrl}/story/respond/{token}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        return (page, token);
    }

    private static ILocator Box(IPage page) => page.GetByPlaceholder("Share what you remember...");

    [Fact]
    public async Task WordsTypedBeforeTheCircuitIsLost_ComeBackAfterTheReload()
    {
        var (page, token) = await OpenInviteAsync();
        await Expect(page.GetByText("kept on this phone")).ToBeVisibleAsync();

        // No Tab, no blur: what a phone has when it is switched away mid-sentence, before the
        // field's own change event ever reached the server.
        await Box(page).FillAsync("We swam every day at the lake.");
        (await page.EvaluateAsync<string?>($"localStorage.getItem('ft-draft:story:{token}:body')"))
            .Should().Be("We swam every day at the lake.");

        await page.ReloadAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await Expect(Box(page)).ToHaveValueAsync("We swam every day at the lake.");
        await Expect(page.GetByText("We kept what you had already written.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task WordsTypedWhileTheConnectionIsDown_AreStillKept()
    {
        var (page, token) = await OpenInviteAsync();
        await Box(page).FillAsync("First sentence.");

        await page.Context.SetOfflineAsync(true);
        await Box(page).FillAsync("First sentence. Second sentence, typed with no connection.");
        await page.Context.SetOfflineAsync(false);

        (await page.EvaluateAsync<string?>($"localStorage.getItem('ft-draft:story:{token}:body')"))
            .Should().Be("First sentence. Second sentence, typed with no connection.");
    }

    [Fact]
    public async Task ASharedMemory_LeavesNoDraftBehind()
    {
        var (page, token) = await OpenInviteAsync();
        await Box(page).FillAsync("A great memory of Bill.");
        await page.Keyboard.PressAsync("Tab");
        await page.GetByRole(AriaRole.Button, new() { Name = "Share this memory" }).ClickAsync();
        await Expect(page.GetByText("Thank you")).ToBeVisibleAsync();

        (await page.EvaluateAsync<string?>($"localStorage.getItem('ft-draft:story:{token}:body')"))
            .Should().BeNull();
    }

    [Fact]
    public async Task OneInvitesDraft_IsNotShownOnAnotherInvite()
    {
        var (page, _) = await OpenInviteAsync();
        await Box(page).FillAsync("Meant for the first invite only.");

        var inviter = await Fixture.Seeder.CreateUserAsync($"inviter-{Guid.NewGuid():N}@example.com");
        var other = await Fixture.Seeder.CreateStoryInviteAsync(
            invitedEmail: $"recipient-{Guid.NewGuid():N}@example.com", invitedByUserId: inviter, unlinkedPersonName: "Ann Other");
        await page.GotoAsync($"{Fixture.BaseUrl}/story/respond/{other}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await Expect(Box(page)).ToHaveValueAsync("");
    }
}
