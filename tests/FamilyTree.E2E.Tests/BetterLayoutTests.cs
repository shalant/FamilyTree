using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// The background search found a better drawing (2026-12-27): asked about once, used if wanted.
[Collection("E2E-Layouts")]
public class BetterLayoutTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task ABetterLayout_IsOfferedOnce_AndKeptWhenChosen()
    {
        var familyId = await Fixture.Seeder.CreateFamilyAsync();
        var parent = await Fixture.Seeder.CreatePersonAsync("Pat", "Offer", familyId);
        var aaron = await Fixture.Seeder.CreatePersonAsync("Aaron", "Offer", familyId);
        var zoe = await Fixture.Seeder.CreatePersonAsync("Zoe", "Offer", familyId);
        await Fixture.Seeder.CreateParentLinkAsync(parent, aaron);
        await Fixture.Seeder.CreateParentLinkAsync(parent, zoe);
        var zoeFirst = new Dictionary<Guid, double> { [zoe] = 0, [parent] = 60, [aaron] = 120 };
        await Fixture.Seeder.CreateSavedLayoutAsync(familyId, zoeFirst);
        var email = $"offer-{Guid.NewGuid():N}@example.com";
        const string password = "CorrectHorseBatteryStaple9!";
        await Fixture.Seeder.CreateLinkedUserAsync(email, password, zoe, familyId, isAdmin: false);

        var page = await NewPageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("your@email.com").FillAsync(email);
        await page.GetByPlaceholder("Your password").FillAsync(password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();

        // No thanks: the tree stays, and a reload doesn't ask again.
        var offer = page.GetByText("found a better layout");
        await Expect(offer).ToBeVisibleAsync();
        await Expect(page.Locator(".ft-better-layout-change")).ToContainTextAsync("It ");
        await SaveScreenshotAsync(page, "better-layout-offer");
        Assert.True(await XAsync(page, "Aaron") < await XAsync(page, "Zoe"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Keep this one" }).ClickAsync();
        await Expect(offer).ToBeHiddenAsync();
        Assert.True(await XAsync(page, "Aaron") < await XAsync(page, "Zoe"));
        await ReloadAsync(page);
        await Expect(offer).ToBeHiddenAsync();

        // Another one is found, and this time they look.
        await Fixture.Seeder.CreateSavedLayoutAsync(familyId, zoeFirst);
        await ReloadAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Show me" }).ClickAsync();
        await Expect(offer).ToBeHiddenAsync();
        await page.WaitForTimeoutAsync(1000);
        Assert.True(await XAsync(page, "Zoe") < await XAsync(page, "Aaron"));

        // Still theirs next time.
        await ReloadAsync(page);
        await Expect(offer).ToBeHiddenAsync();
        Assert.True(await XAsync(page, "Zoe") < await XAsync(page, "Aaron"));

        // On a phone too they can go back, from the control panel.
        await page.SetViewportSizeAsync(390, 844);
        await page.Locator(".ft-appbar-family-title").ClickAsync();
        var choices = page.Locator(".ft-mobile-panel-layout");
        await Expect(choices).ToHaveCountAsync(2);
        await SaveScreenshotAsync(page, "better-layout-phone-choice");
        await choices.First.ClickAsync();
        await Expect(page.Locator(".ft-mobile-panel")).ToHaveCountAsync(0);
        await page.WaitForTimeoutAsync(1000);
        Assert.True(await XAsync(page, "Aaron") < await XAsync(page, "Zoe"));

        // And change their mind again after a reload: it is still in the list, and not asked about.
        await ReloadAsync(page);
        await Expect(offer).ToBeHiddenAsync();
        Assert.True(await XAsync(page, "Aaron") < await XAsync(page, "Zoe"));
        await page.Locator(".ft-appbar-family-title").ClickAsync();
        await Expect(choices).ToHaveCountAsync(2);
        await choices.Last.ClickAsync();
        await page.WaitForTimeoutAsync(1000);
        Assert.True(await XAsync(page, "Zoe") < await XAsync(page, "Aaron"));
    }

    private static async Task ReloadAsync(IPage page)
    {
        await page.ReloadAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator(".person-node")).ToHaveCountAsync(3);
        await Expect(page.Locator("#ft-viewport")).ToHaveCSSAsync("opacity", "1");
        await page.WaitForTimeoutAsync(1500); // the cover fades, then the offer would open
    }

    private static async Task<double> XAsync(IPage page, string name) =>
        (await page.Locator($".person-node[title^='{name}']").BoundingBoxAsync())!.X;

    private static async Task SaveScreenshotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
        {
            await page.WaitForTimeoutAsync(500);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png") });
        }
    }
}
