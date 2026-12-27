using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// A family file uploaded from Admin (2026-12-27): looked over, added, and taken back.
[Collection("E2E-Layouts")]
public class FamilyFileImportTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task AFamilyFile_IsShownFirst_ThenAdded_ThenRemoved()
    {
        var familyId = await Fixture.Seeder.CreateFamilyAsync();
        var me = await Fixture.Seeder.CreatePersonAsync("Iris", "Upload", familyId);
        var email = $"upload-{Guid.NewGuid():N}@example.com";
        const string password = "CorrectHorseBatteryStaple9!";
        var user = await Fixture.Seeder.CreateLinkedUserAsync(email, password, me, familyId, isAdmin: true);
        await Fixture.Seeder.MakeSuperUserAsync(user);

        var page = await NewPageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("your@email.com").FillAsync(email);
        await page.GetByPlaceholder("Your password").FillAsync(password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync();

        await page.GotoAsync($"{Fixture.BaseUrl}/admin");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator(".ft-family-import")).ToBeVisibleAsync();
        const string file = """
            {"people":[
              {"id":"00000000-0000-0000-0000-000000000001","firstName":"Iris","lastName":"Upload"},
              {"id":"00000000-0000-0000-0000-000000000002","firstName":"Jonah","lastName":"Upload","birthDate":"1990-01-01","birthDatePrecision":"Year"}],
             "relationships":[{"personAId":"00000000-0000-0000-0000-000000000001","personBId":"00000000-0000-0000-0000-000000000002","type":"Parent"}]}
            """;
        await page.Locator(".ft-family-import input[type='file']").SetInputFilesAsync(new FilePayload
        { Name = "family.json", MimeType = "application/json", Buffer = System.Text.Encoding.UTF8.GetBytes(file) });

        var preview = page.Locator(".ft-import-preview");
        await Expect(preview).ToContainTextAsync("Jonah Upload");
        await Expect(preview).ToContainTextAsync("1 people are already on the tree");
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
            await page.Locator(".ft-family-import").ScreenshotAsync(new() { Path = Path.Combine(dir, "family-import.png") });

        await page.Locator("button.ft-import-apply").ClickAsync();
        await Expect(page.Locator(".ft-import-result")).ToContainTextAsync("Added 1 people and 1 links");
        await page.Locator("button.ft-import-undo").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove them" }).ClickAsync();
        await Expect(page.Locator(".ft-import-result")).ToBeHiddenAsync();
    }
}
