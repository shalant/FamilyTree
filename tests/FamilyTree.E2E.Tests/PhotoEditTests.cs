using Microsoft.Playwright;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// The parts of photo editing only a browser can show. The picture is served by the test, so no blob
// storage is needed; what the server does with an edit is in FamilyTree.Core.Tests/PhotoEditTests.
[Collection("E2E-Photos")]
public class PhotoEditTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    private const string Password = "CorrectHorseBatteryStaple9!";

    [Fact]
    public async Task OnAPhone_ThePreviewTurns_AndPhotosCanBeShrunkBeforeUpload()
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        var email = $"photo-{Guid.NewGuid():N}@example.com";
        await Fixture.Seeder.CreateLinkedUserAsync(email, Password, rose, family, isAdmin: true);   // may edit any photo
        await Fixture.Seeder.CreatePhotoAsync(rose);

        var context = await NewContextAsync(new() { IgnoreHTTPSErrors = true, ViewportSize = new() { Width = 390, Height = 800 }, HasTouch = true });
        var page = await context.NewPageAsync();
        using var picture = new MemoryStream();
        using (var image = new Image<Rgba32>(60, 40, new Rgba32(60, 140, 60))) image.SaveAsPng(picture);
        await page.RouteAsync("**/media/*", route => route.FulfillAsync(new() { BodyBytes = picture.ToArray(), ContentType = "image/png" }));

        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("input[type='email']").FillAsync(email);
        await page.Locator("input[type='password']").FillAsync(Password);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(Password);
        await page.Locator("form[action='/auth/do-login'] button[type='submit']").ClickAsync();
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync();
        await page.GotoAsync($"{Fixture.BaseUrl}/people/{rose}/media");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Shrinking a photo before upload reads it through a blob: address, which the security
        // header blocked until 2026-12-25, so full-size files were sent.
        Assert.True(await page.EvaluateAsync<bool>(@"() => new Promise(done => {
            const c = document.createElement('canvas'); c.width = c.height = 2;
            c.toBlob(b => { const i = new Image(); i.onload = () => done(true); i.onerror = () => done(false); i.src = URL.createObjectURL(b); });
        })"));

        // The actions under a photo line up in two columns, one line each.
        var actions = page.Locator(".ft-photo-tile__action");
        await Expect(actions.First).ToBeVisibleAsync();
        var lefts = await actions.EvaluateAllAsync<double[]>("all => all.map(a => Math.round(a.getBoundingClientRect().left))");
        Assert.Equal(2, lefts.Distinct().Count());
        Assert.True(await actions.EvaluateAllAsync<bool>("all => all.every(a => a.getBoundingClientRect().height <= 46)"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Rotate or crop" }).ClickAsync();
        var canvas = page.Locator(".ft-crop canvas");
        await Expect(canvas).ToHaveAttributeAsync("width", "60");
        await page.GetByRole(AriaRole.Button, new() { Name = "Turn right" }).ClickAsync();
        await Expect(canvas).ToHaveAttributeAsync("width", "40");
        await Expect(canvas).ToHaveAttributeAsync("height", "60");

        var bounds = (await canvas.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(bounds.X + 2, bounds.Y + 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2, new() { Steps = 3 });
        await page.Mouse.UpAsync();
        await Expect(page.Locator(".ft-crop__box")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeInViewportAsync();
    }

    [Fact]
    public async Task OnAPhone_PhotosPage_LinksASecondPersonAndShowsTheirPhotos()
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        await Fixture.Seeder.CreatePersonAsync("Sam", "Stone", family, new DateOnly(1928, 1, 1));
        var email = $"photos-{Guid.NewGuid():N}@example.com";
        await Fixture.Seeder.CreateLinkedUserAsync(email, Password, rose, family, isAdmin: true);
        await Fixture.Seeder.CreatePhotoAsync(rose);

        var context = await NewContextAsync(new() { IgnoreHTTPSErrors = true, ViewportSize = new() { Width = 390, Height = 800 }, HasTouch = true });
        var page = await context.NewPageAsync();
        using var picture = new MemoryStream();
        using (var image = new Image<Rgba32>(60, 40, new Rgba32(60, 140, 60))) image.SaveAsPng(picture);
        await page.RouteAsync("**/media/*", route => route.FulfillAsync(new() { BodyBytes = picture.ToArray(), ContentType = "image/png" }));

        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("input[type='email']").FillAsync(email);
        await page.Locator("input[type='password']").FillAsync(Password);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(Password);
        await page.Locator("form[action='/auth/do-login'] button[type='submit']").ClickAsync();
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Open menu" }).ClickAsync();
        await page.Locator(".ft-drawer-item", new() { HasText = "Photos" }).ClickAsync();
        await Expect(page.Locator(".ft-photo-tile__person")).ToHaveTextAsync(["Rose Garden"]);

        await page.GetByRole(AriaRole.Button, new() { Name = "Who is in this photo" }).ClickAsync();
        var dialog = page.Locator(".mud-dialog");
        await dialog.GetByPlaceholder("Search by name…").ClickAsync();
        await page.Keyboard.TypeAsync("Sam");
        await page.GetByRole(AriaRole.Option, new() { Name = "Sam Stone" }).ClickAsync();
        await Expect(dialog.Locator(".ft-person-chip")).ToHaveCountAsync(2);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Expect(page.Locator(".ft-photo-tile__person")).ToHaveCountAsync(2);

        await page.GetByRole(AriaRole.Button, new() { Name = "Show photos of Sam Stone" }).ClickAsync();
        await Expect(page.Locator(".ft-photos-filter .ft-person-chip")).ToContainTextAsync("Sam Stone");
        await Expect(page.Locator(".ft-photo-tile")).ToHaveCountAsync(1);
    }
}
