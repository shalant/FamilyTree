using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Lighthouse basics (2026-12-04): description, main landmark and static file caching.
public class PageBasicsTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task SignInPage_HasADescriptionAndAMainLandmark()
    {
        var page = await NewPageAsync();
        await page.GotoAsync(Fixture.BaseUrl);

        await Expect(page.Locator("meta[name=description]")).ToHaveCountAsync(1);
        await Expect(page.Locator("main .auth-card")).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData("/css/app.css?v=1", "public, max-age=31536000, immutable")]
    [InlineData("/images/arborkin-logo__transparent.png", "public, max-age=604800")]
    [InlineData("/js/ftUtils.js", null)]
    public async Task StaticFiles_SayHowLongToKeepThem(string path, string? expected)
    {
        await using var api = await Fixture.Playwright.APIRequest.NewContextAsync(new()
        {
            BaseURL = Fixture.BaseUrl,
            IgnoreHTTPSErrors = true,
        });

        var response = await api.GetAsync(path);

        Assert.True(response.Ok);
        Assert.Equal(expected, response.Headers.GetValueOrDefault("cache-control"));
    }
}
