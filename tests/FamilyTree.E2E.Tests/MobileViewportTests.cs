using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Targets the 6-of-7 mobile CSS bugs from the mobile refinement round (CLAUDE.md's
// "Mobile/Tablet Responsive Pattern" section) that had ZERO automated coverage before
// this branch — they're all real CSS/layout facts (touch target size, drawer height,
// close animation, the ?focus= caret bug) that bUnit structurally cannot see, since it
// diffs a virtual DOM rather than running a real CSS layout engine. This is also
// exactly the category CLAUDE.md flags as a "known gap" in manual testing (the
// browser-automation tooling used for live testing couldn't reliably shrink its own
// viewport) — Playwright's headless Chromium has no such limitation.
public class MobileViewportTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    // iPhone 12 Pro dimensions — comfortably under the 768px breakpoint in app.css.
    private static readonly ViewportSize MobileViewport = new() { Width = 390, Height = 844 };

    // A real login POSTs to /auth/do-login, which is rate-limited (5 requests per 15
    // min per IP — a deliberate security feature, not something to weaken for tests).
    // Every test method in this class used to log in independently, which alone burned
    // 4 of that budget in one run and collided with GoldenPathTests/NavigationFlowTests'
    // own logins in the shared collection ("toomany" — confirmed via the fixture's
    // AppLogTail-style diagnostics before this fix). Logging in ONCE and reusing
    // Playwright's storage state (cookies) across every test's own fresh context is the
    // standard fix — each test still gets an isolated browser context, just not an
    // independent real login.
    private static readonly SemaphoreSlim AuthLock = new(1, 1);
    private static string? _cachedStorageState;
    private static Guid _sharedPersonId;

    private async Task<(IPage page, Guid personId)> NewMobilePageAsync(ViewportSize? viewport = null, bool touch = false)
    {
        if (_cachedStorageState is null)
        {
            await AuthLock.WaitAsync();
            try
            {
                if (_cachedStorageState is null)
                {
                    var familyId = await Fixture.Seeder.CreateFamilyAsync();
                    _sharedPersonId = await Fixture.Seeder.CreatePersonAsync("Mo", "Bile", familyId);
                    var email = $"mobile-test-{Guid.NewGuid():N}@example.com";
                    const string password = "CorrectHorseBatteryStaple9!";
                    await Fixture.Seeder.CreateLinkedUserAsync(email, password, _sharedPersonId, familyId);

                    var loginContext = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
                    {
                        IgnoreHTTPSErrors = true,
                        ViewportSize = MobileViewport,
                    });
                    var loginPage = await loginContext.NewPageAsync();
                    await loginPage.GotoAsync(Fixture.BaseUrl);
                    await loginPage.WaitForLoadStateAsync(LoadState.NetworkIdle);
                    await loginPage.GetByPlaceholder("your@email.com").FillAsync(email);
                    await loginPage.GetByPlaceholder("Your password").FillAsync(password);
                    await Expect(loginPage.Locator("input[name='email']")).ToHaveValueAsync(email);
                    await Expect(loginPage.Locator("input[name='password']")).ToHaveValueAsync(password);
                    await loginPage.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
                    await loginPage.WaitForLoadStateAsync(LoadState.NetworkIdle);

                    _cachedStorageState = await loginContext.StorageStateAsync();
                    await loginContext.CloseAsync();
                }
            }
            finally
            {
                AuthLock.Release();
            }
        }

        var context = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true,
            ViewportSize = viewport ?? MobileViewport,
            HasTouch = touch,
            IsMobile = touch,
            StorageState = _cachedStorageState,
        });
        var page = await context.NewPageAsync();
        return (page, _sharedPersonId);
    }

    // The drawer's entrance is an overshoot-then-settle bounce (ft-nav-drop, 0.38s) —
    // measuring bounding boxes mid-animation caught transient, smaller-than-final sizes
    // and produced flaky-looking failures unrelated to any real CSS regression. Settle
    // past the animation's own duration before measuring anything.
    // A fixed delay was not enough on a slow CI runner (a 52px row measured 51.5px, 2026-12-23).
    private static Task SettleDrawerAnimationAsync(IPage page) => page.Locator(".ft-mobile-nav")
        .EvaluateAsync("e => Promise.all(e.getAnimations({ subtree: true }).filter(a => a.effect.getTiming().iterations !== Infinity).map(a => a.finished))");

    [Fact]
    public async Task MobileDrawer_TouchTargetsMeetMinimumSize()
    {
        var (page, _) = await NewMobilePageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.Locator(".ft-hamburger-btn").ClickAsync();
        await Expect(page.Locator(".ft-mobile-nav")).ToBeVisibleAsync();
        await SettleDrawerAnimationAsync(page);

        // WAI-ARIA / Apple HIG minimum touch target — CLAUDE.md documents both
        // .ft-drawer-close (was 27x26px) and .ft-drawer-item rows (was 38px tall) as
        // real bugs found on a real Android device and fixed to be exactly compliant.
        var closeBox = await page.Locator(".ft-drawer-close").BoundingBoxAsync();
        Assert.NotNull(closeBox);
        Assert.True(closeBox!.Width >= 44, $"Close button width {closeBox.Width} < 44px");
        Assert.True(closeBox.Height >= 44, $"Close button height {closeBox.Height} < 44px");

        var itemBox = await page.Locator(".ft-drawer-item").First.BoundingBoxAsync();
        Assert.NotNull(itemBox);
        Assert.True(itemBox!.Height >= 44, $"Drawer item height {itemBox.Height} < 44px");
    }

    // 2026-11-15, Doug on his phone: the drawer's text was too small for an older relative to read
    // comfortably (14px rows, 11px role label). Rows are now 18px text on 56px rows.
    [Fact]
    [Trait("Category", "Regression")]
    public async Task MobileDrawer_TextIsLargeEnoughToReadComfortably()
    {
        var (page, _) = await NewMobilePageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.Locator(".ft-hamburger-btn").ClickAsync();
        await Expect(page.Locator(".ft-mobile-nav")).ToBeVisibleAsync();
        await SettleDrawerAnimationAsync(page);

        var itemFont = await page.Locator(".ft-drawer-item span").First
            .EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        Assert.True(itemFont >= 17, $"Drawer item text is {itemFont}px, under 17px.");

        var itemBox = await page.Locator(".ft-drawer-item").First.BoundingBoxAsync();
        Assert.NotNull(itemBox);
        Assert.True(itemBox!.Height >= 52, $"Drawer item height {itemBox.Height} < 52px");

        var nameFont = await page.Locator(".ft-drawer-username")
            .EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        Assert.True(nameFont >= 16, $"Drawer name is {nameFont}px, under 16px.");
    }

    [Fact]
    public async Task MobileDrawer_MaxHeightAllowsNearlyFullViewport_NotAFlat55vh()
    {
        var (page, _) = await NewMobilePageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.Locator(".ft-hamburger-btn").ClickAsync();
        await Expect(page.Locator(".ft-mobile-nav")).ToBeVisibleAsync();
        await SettleDrawerAnimationAsync(page);

        // max-height is a ceiling, not a forced height — this 7-item nav list naturally
        // renders around 385px regardless of the cap, which is correct (no reason to
        // stretch a short list to fill an 844px screen). The actual guarantee worth
        // testing is the CSS property's *value*, not the rendered box size: the old bug
        // was max-height: 55vh (~464px on this viewport), a real ceiling a longer list
        // would have hit well short of the screen; the fix is calc(100dvh - 76px)
        // (~768px here). Read getComputedStyle directly rather than asserting on
        // content-dependent rendered height.
        var maxHeightPx = await page.Locator(".ft-mobile-nav")
            .EvaluateAsync<string>("el => getComputedStyle(el).maxHeight");
        var value = double.Parse(maxHeightPx.Replace("px", ""));

        Assert.True(value > 700, $"max-height computed to {maxHeightPx}, looks like the old 55vh cap (~464px on this viewport), not calc(100dvh - 76px) (~768px)");
    }

    [Fact]
    public async Task MobileDrawer_ClosesAndIsRemovedFromLayout()
    {
        var (page, _) = await NewMobilePageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.Locator(".ft-hamburger-btn").ClickAsync();
        await Expect(page.Locator(".ft-mobile-nav")).ToBeVisibleAsync();

        await page.Locator(".ft-drawer-close").ClickAsync();

        // CustomAppBar's two-phase close (apply --closing, delay 250ms, then unmount)
        // means immediately-not-visible isn't enough to prove — wait past the delay and
        // confirm the element is actually gone, not just faded out and forgotten
        // (the exact stuck-overlay failure mode the pointer-events:none safety net and
        // this test both guard against).
        await Expect(page.Locator(".ft-mobile-nav")).Not.ToBeAttachedAsync(new() { Timeout = 2000 });
    }

    // The canvas captures the pointer to pan, which sends a click meant for anything on a person
    // to the viewport unless canvas-interaction.js lists it. Only a real browser shows that.
    [Fact]
    public async Task StoryMark_OpensThatPersonsStories()
    {
        var (page, personId) = await NewMobilePageAsync();
        await Fixture.Seeder.CreateStoryAsync(personId, "The last tram", "The shop stayed open until it had gone.");
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var mark = page.Locator(".person-story-mark");
        await Expect(mark).ToBeVisibleAsync();
        await Screenshot(page, "story-mark-tree");
        await mark.ClickAsync();

        await Expect(page.GetByText("The last tram")).ToBeInViewportAsync();
        await Screenshot(page, "story-mark-drawer");
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task AddPhotoBadge_GoesToThatPersonsPhotos()
    {
        var (page, personId) = await NewMobilePageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.Locator(".person-add-photo").ClickAsync();

        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/people/{personId}/media"));
    }

    private static async Task Screenshot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
        {
            await Task.Delay(600);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png") });
        }
    }

    [Fact]
    public async Task IdentityCaret_IsTappable_OnAFocusQueryStringUrl()
    {
        var (page, personId) = await NewMobilePageAsync();

        // Regression for the exact bug in CustomAppBarTests.
        // TappingIdentityBlock_TogglesMobilePanel_WhenUrlHasFocusQueryString, confirmed
        // here against a real rendered mobile viewport rather than bUnit's virtual DOM.
        await page.GotoAsync($"{Fixture.BaseUrl}/?focus={personId}");

        // NetworkIdle covers the page load and the SignalR circuit's initial WebSocket
        // upgrade, but not the async work the circuit then does *over* that connection
        // (loading people/couples, resolving Focus into TreeContext) — waiting on the
        // caret itself, which CustomAppBar only renders once CanRevealMobileToolbar is
        // true, is a direct signal of the thing actually under test rather than a
        // fixed delay guessing how long that resolution takes.
        var identityBlock = page.Locator(".ft-appbar-family-title");
        await Expect(identityBlock).ToBeVisibleAsync();
        await Expect(page.Locator(".ft-appbar-caret")).ToBeVisibleAsync();

        await identityBlock.ClickAsync();
        await Expect(page.Locator(".ft-mobile-panel")).ToBeVisibleAsync();
    }

    // 2026-12-27: a phone held sideways is wider than 768px, so it got the desktop layout.
    [Fact]
    [Trait("Category", "Regression")]
    public async Task PhoneHeldSideways_GetsThePhoneLayout_AndThePanelFits()
    {
        var (page, _) = await NewMobilePageAsync(new() { Width = 844, Height = 390 }, touch: true);
        await page.GotoAsync(Fixture.BaseUrl);
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await Expect(page.Locator(".ft-loading-surface")).ToHaveCountAsync(0);

        await Expect(page.Locator(".ft-hamburger-btn")).ToBeVisibleAsync();
        await Expect(page.Locator(".ft-nav-desktop")).ToBeHiddenAsync();
        await Expect(page.Locator(".ft-toolbar-mini")).ToBeVisibleAsync();
        await Expect(page.Locator(".ft-toolbar-full")).ToHaveCountAsync(0);
        await ShotAsync(page, "sideways-tree");

        await page.Locator(".ft-appbar-family-title").ClickAsync();
        var panel = page.Locator(".ft-mobile-panel");
        await Expect(panel).ToBeVisibleAsync();
        await panel.EvaluateAsync("e => Promise.all(e.getAnimations().map(a => a.finished))");
        var box = await panel.BoundingBoxAsync();
        Assert.True(box!.Y + box.Height <= 390.5, $"The panel ends at {box.Y + box.Height}px on a 390px screen.");
        var hint = await page.Locator(".ft-tree-hint").BoundingBoxAsync();
        Assert.True(hint!.Y >= box.Y + box.Height, "The first-visit hint covers the open panel.");
        await ShotAsync(page, "sideways-panel");
    }

    [Fact]
    public async Task ShortWindowWithAMouse_KeepsTheDesktopLayout()
    {
        var (page, _) = await NewMobilePageAsync(new() { Width = 900, Height = 450 });
        await page.GotoAsync(Fixture.BaseUrl);
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await Expect(page.Locator(".ft-loading-surface")).ToHaveCountAsync(0);

        await Expect(page.Locator(".ft-hamburger-btn")).ToBeHiddenAsync();
        await Expect(page.Locator(".ft-nav-desktop")).ToBeVisibleAsync();
    }

    // 2026-12-27: even faint decade labels were too much on a phone.
    [Fact]
    [Trait("Category", "Regression")]
    public async Task DecadeLabelsOnAPhone_ShowWhileTheTreeMoves_ThenFade()
    {
        var (page, _) = await NewMobilePageAsync(touch: true);
        await page.GotoAsync(Fixture.BaseUrl);
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await Expect(page.Locator(".ft-loading-surface")).ToHaveCountAsync(0);
        var label = page.Locator(".ft-band-label").First;
        await Expect(label).ToHaveCSSAsync("opacity", "0");

        await page.Mouse.MoveAsync(300, 650);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(280, 600, new() { Steps = 5 });
        await Expect(label).ToHaveCSSAsync("opacity", "0.85");
        await ShotAsync(page, "years-while-moving");
        await page.Mouse.UpAsync();

        await Expect(label).ToHaveCSSAsync("opacity", "0");
        await ShotAsync(page, "years-at-rest");
    }

    private static async Task ShotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"{name}.png") });
    }
}
