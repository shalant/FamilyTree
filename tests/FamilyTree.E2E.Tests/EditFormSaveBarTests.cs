using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Found live 2026-12-14: Save sat at the foot of a long form, off screen. The bar that pins it was
// itself defeated at first by the site-wide overflow rule on body, which only a real browser shows.
// In the invite-only collection for its separate sign-in limit.
[Collection("E2E-InviteOnly")]
public class EditFormSaveBarTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    [Trait("Category", "Regression")]
    public async Task SaveIsOnScreen_WithoutScrolling_OnDesktopAndPhone()
    {
        var familyId = await Fixture.Seeder.CreateFamilyAsync();
        var p = await Fixture.Seeder.CreatePersonAsync("Rose", "Saver", familyId);
        var email = $"savebar-{Guid.NewGuid():N}@example.com";
        const string password = "CorrectHorseBatteryStaple9!";
        await Fixture.Seeder.CreateLinkedUserAsync(email, password, p, familyId, isAdmin: true);

        var page = await NewPageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("your@email.com").FillAsync(email);
        await page.GetByPlaceholder("Your password").FillAsync(password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator("#ft-viewport")).ToHaveCSSAsync("opacity", "1");

        await page.GotoAsync($"{Fixture.BaseUrl}/people/{p}/edit");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save changes" });
        await Expect(save).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(800);
        await Expect(save).ToBeInViewportAsync();

        await page.SetViewportSizeAsync(390, 740);
        await page.WaitForTimeoutAsync(800);
        await Expect(save).ToBeInViewportAsync();
    }
}
