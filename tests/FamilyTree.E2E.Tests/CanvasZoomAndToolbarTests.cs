using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Seen live 2026-12-12 on a laptop: a trackpad swipe shrank the tree to almost nothing (every
// wheel event was a 10% step, down to 5%), and a dragged toolbar sat off the bottom of the window,
// because its saved position was only kept on screen at page load and while dragging.
// In the invite-only collection only for its separate app process: it signs in a seeded user, and
// the main app is already at the 5-per-15-minutes sign-in limit.
[Collection("E2E-InviteOnly")]
public class CanvasZoomAndToolbarTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    [Trait("Category", "Regression")]
    public async Task WheelZoomIsProportionalAndBounded_AndADraggedToolbarStaysOnScreen()
    {
        var familyId = await Fixture.Seeder.CreateFamilyAsync();
        var parent = await Fixture.Seeder.CreatePersonAsync("Pat", "Zoomer", familyId);
        // Born on this day in an earlier leap-safe year, so today's line shows above the tree.
        var now = DateTime.Today;
        var focus = await Fixture.Seeder.CreatePersonAsync("Zoe", "Zoomer", familyId, new DateOnly(2000, now.Month, now.Day));
        await Fixture.Seeder.CreateParentLinkAsync(parent, focus);
        var email = $"zoom-{Guid.NewGuid():N}@example.com";
        const string password = "CorrectHorseBatteryStaple9!";
        await Fixture.Seeder.CreateLinkedUserAsync(email, password, focus, familyId, isAdmin: true);

        var page = await NewPageAsync();
        // Notes how solid the canvas was at the moment the loading surface left the page.
        await page.AddInitScriptAsync("""
            new MutationObserver((changes) => {
                for (const c of changes) for (const n of c.removedNodes) {
                    const tree = document.getElementById('ft-viewport');
                    if (n.classList?.contains('ft-loading-surface') && tree)
                        window.ftOpacityAtUncover = getComputedStyle(tree).opacity;
                }
            }).observe(document, { childList: true, subtree: true });
            """);
        // Notes where the first leaf's sway had got to on each loading screen, at the moment one replaced
        // the other. The connection is held back so the first screen is well into its animation.
        await page.RouteAsync("**/_blazor/negotiate**", async route =>
        {
            await Task.Delay(3000);
            await route.ContinueAsync();
        });
        await page.AddInitScriptAsync("""
            const swayed = (root) => {
                const a = root?.querySelector('.ft-loading-nodes path')?.getAnimations()
                    .find(x => x.animationName === 'ft-loading-sway');
                return a ? a.currentTime - a.effect.getTiming().delay : 0;
            };
            let original;
            Object.defineProperty(window, 'ftHideSplash', {
                configurable: true,
                set(f) { original = f; },
                get() {
                    return original && (() => {
                        const splash = document.getElementById('ft-splash');
                        if (!splash) return original();
                        const before = swayed(splash);
                        original();
                        const next = document.querySelector('.ft-loading-surface--resumed');
                        if (next) window.ftJumpAtSwap = Math.abs(swayed(next) - before);
                    });
                }
            });
            """);
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("your@email.com").FillAsync(email);
        await page.GetByPlaceholder("Your password").FillAsync(password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator("#ft-viewport")).ToHaveCSSAsync("opacity", "1");

        // The second loading screen carries on where the first was, not from the start (2026-12-25).
        var jump = await page.EvaluateAsync<double?>("() => window.ftJumpAtSwap ?? null");
        Assert.True(jump is < 300, $"the loading animation jumped {jump} ms when the screens swapped");

        // Loading screen straight to tree, no white in between (found live 2026-12-24).
        await Expect(page.Locator(".ft-loading-surface")).ToHaveCountAsync(0);
        Assert.Equal("1", await page.EvaluateAsync<string>("() => window.ftOpacityAtUncover"));
        Assert.Contains("gradient", await page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundImage"));

        // Today's birthday is above the tree, and shows on a phone as well. 1 January reads as year-only.
        if (now is not { Month: 1, Day: 1 })
        {
            var line = page.GetByRole(AriaRole.Button, new() { Name = $"Zoe Zoomer turns {now.Year - 2000} today." });
            await Expect(line).ToBeVisibleAsync();
            var size = page.ViewportSize!;
            await page.SetViewportSizeAsync(390, 844);
            await Expect(line).ToBeVisibleAsync();
            if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } otdShots)
                await page.ScreenshotAsync(new() { Path = Path.Combine(otdShots, "on-this-day-phone.png") });
            await page.SetViewportSizeAsync(size.Width, size.Height);
        }

        Task<double> ZoomAsync() => page.EvaluateAsync<double>(
            "() => new DOMMatrix(getComputedStyle(document.getElementById('ft-transform')).transform).a");

        await page.Mouse.MoveAsync(640, 360);

        // A two-person family is framed with room to spare, and nobody is lost yet.
        Assert.InRange(await ZoomAsync(), 0.3, 1.1001);
        var backToMe = page.GetByRole(AriaRole.Button, new() { Name = "Back to me" });
        await Expect(backToMe).ToBeHiddenAsync();

        // A trackpad's tiny scroll moves the zoom a little, not a whole step.
        var start = await ZoomAsync();
        await page.Mouse.WheelAsync(0, 4);
        await page.WaitForTimeoutAsync(200);
        Assert.InRange(await ZoomAsync(), start * 0.98, start * 0.999);

        // Zoomed right in and dragged hard into each corner, someone is still on screen: the canvas's
        // empty margins used to fill the window with nothing (seen live 2026-12-23).
        for (var i = 0; i < 40; i++) await page.Mouse.WheelAsync(0, -100);
        foreach (var (fromX, fromY, toX, toY) in new[] { (100, 200, 1200, 650), (1200, 650, 100, 200) })
        {
            for (var i = 0; i < 6; i++)
            {
                await page.Mouse.MoveAsync(fromX, fromY);
                await page.Mouse.DownAsync();
                await page.Mouse.MoveAsync(toX, toY, new() { Steps = 4 });
                await page.Mouse.UpAsync();
            }
            var onScreen = await page.EvaluateAsync<int>("""
                () => [...document.querySelectorAll('.person-node')].filter(n => {
                    const r = n.getBoundingClientRect(), x = r.x + r.width / 2, y = r.y + r.height / 2;
                    return x > 0 && x < innerWidth && y > 0 && y < innerHeight;
                }).length
                """);
            Assert.True(onScreen > 0, $"Nobody on screen after dragging towards {toX},{toY}.");
        }
        // Drag on until only the parent is in sight: "Back to me" appears and brings Zoe back.
        for (var i = 0; i < 6; i++)
        {
            await page.Mouse.MoveAsync(100, 200);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(1200, 650, new() { Steps = 4 });
            await page.Mouse.UpAsync();
        }
        await Expect(backToMe).ToBeVisibleAsync();
        await backToMe.ClickAsync();
        await Expect(backToMe).ToBeHiddenAsync();
        await Expect(page.Locator(".person-node--me")).ToBeInViewportAsync();

        // A drag that starts on a face moves the tree and opens nobody.
        Task<string> ViewAsync() => page.EvaluateAsync<string>("() => document.getElementById('ft-transform').style.transform");
        var face = (await page.Locator(".person-node--me").BoundingBoxAsync())!;
        var before = await ViewAsync();
        await page.Mouse.MoveAsync(face.X + face.Width / 2, face.Y + face.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(face.X + 150, face.Y + 90, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        await page.WaitForTimeoutAsync(500);
        Assert.NotEqual(before, await ViewAsync());
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Show me on the tree" })).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Focus tree here" })).ToBeHiddenAsync();

        // "Show me on the tree" closes the panel and lights the line to the parent until Done.
        await page.Locator($".person-node[aria-label^='Pat Zoomer']").ClickAsync();
        // Pat's own lines stand out meanwhile, thicker than the rest really are on screen.
        await Expect(page.Locator(".ft-viewport--lit g.ft-line-lit").First).ToBeAttachedAsync();
        await Expect(page.Locator("g.ft-line-lit path").First).ToHaveCSSAsync("stroke-width", "3.5px");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show me on the tree" }).ClickAsync();
        await Expect(page.Locator(".ft-path-banner")).ToContainTextAsync("Pat is your parent");
        await Expect(page.Locator(".ft-path")).ToHaveCountAsync(1);
        await Expect(page.Locator(".person-node.ft-onpath")).ToHaveCountAsync(2);
        await page.WaitForTimeoutAsync(800); // the panel slides away
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, "show-path.png") });
        await page.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await Expect(page.Locator(".ft-path")).ToHaveCountAsync(0);

        // Closing the panel ends the fading but leaves the lines lit, until a tap on the tree itself.
        await page.Locator($".person-node[aria-label^='Pat Zoomer']").ClickAsync();
        await Expect(page.Locator(".ft-viewport--lit")).ToHaveCountAsync(1);
        await page.Locator(".mud-overlay-drawer").ClickAsync(new() { Position = new() { X = 200, Y = 600 } });
        await Expect(page.Locator(".ft-viewport--lit")).ToHaveCountAsync(0);
        await Expect(page.Locator("g.ft-line-lit").First).ToBeAttachedAsync();
        await page.WaitForTimeoutAsync(500); // the panel slides away
        await page.Mouse.ClickAsync(200, 600);
        await Expect(page.Locator("g.ft-line-lit")).ToHaveCountAsync(0);

        await page.Mouse.MoveAsync(640, 360);

        // A year never sits on a person: put someone under one and it steps aside.
        var year = await page.EvaluateAsync<int>("""
            () => {
                const labels = [...document.querySelectorAll('.ft-band-label')];
                const i = labels.findIndex(l => l.style.visibility === 'visible');
                const view = new DOMMatrix(getComputedStyle(document.getElementById('ft-transform')).transform);
                const node = document.querySelector('.person-node:not(.person-node--me)');
                node.style.left = ((20 - view.e) / view.a - parseFloat(node.style.width) / 2) + 'px';
                node.style.top = (parseFloat(labels[i].dataset.canvasY) - parseFloat(node.style.height) / 2) + 'px';
                return i;
            }
            """);
        await page.Mouse.WheelAsync(0, 1);
        await Expect(page.Locator(".ft-band-label").Nth(year)).ToBeHiddenAsync();

        // Too small to read, "Back to me" is offered even with your own leaf on screen. The canvas
        // is stretched to stand in for a big tree: a small one cannot zoom out that far.
        await page.EvaluateAsync("() => document.getElementById('ft-transform').firstElementChild.style.height = '6000px'");
        for (var i = 0; i < 60; i++) await page.Mouse.WheelAsync(0, 100);
        await Expect(backToMe).ToBeVisibleAsync();
        await backToMe.ClickAsync();
        await Expect(backToMe).ToBeHiddenAsync();
        await page.EvaluateAsync("() => document.getElementById('ft-transform').firstElementChild.style.height = ''");

        await page.Mouse.MoveAsync(640, 360);
        start = await ZoomAsync();

        // However long the swipe, a small tree never gets smaller than 30%.
        for (var i = 0; i < 60; i++) await page.Mouse.WheelAsync(0, 100);
        await page.WaitForTimeoutAsync(300);
        Assert.InRange(await ZoomAsync(), 0.299, 0.301);

        // Drag the toolbar to the bottom of the window, then make the window shorter.
        var toolbar = page.Locator("#ft-toolbar");
        var grip = (await toolbar.Locator("[data-drag-handle]").First.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(300, 719, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        await page.WaitForTimeoutAsync(500);

        await page.SetViewportSizeAsync(1000, 450);
        await page.WaitForTimeoutAsync(800);

        var box = (await toolbar.BoundingBoxAsync())!;
        Assert.InRange(box.X, 0, 1000 - box.Width);
        Assert.InRange(box.Y, 0, 450 - box.Height + 1);

        // The invite paths flowcharts fit a phone as well as a computer.
        await page.GotoAsync($"{Fixture.BaseUrl}/invite-paths");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        foreach (var (width, height, name) in new[] { (1280, 900, "desktop"), (390, 844, "phone") })
        {
            await page.SetViewportSizeAsync(width, height);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "The map" })).ToBeVisibleAsync();
            var overflow = await page.EvaluateAsync<int>("""
                () => [...document.querySelectorAll('.ft-flow__box')]
                    .filter(b => b.getBoundingClientRect().right > innerWidth || b.getBoundingClientRect().left < 0).length
                """);
            Assert.Equal(0, overflow);
            if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } shots)
                await page.ScreenshotAsync(new() { Path = Path.Combine(shots, $"invite-paths-{name}.png"), FullPage = true });
        }

        // Found live 2026-12-14: Save sat at the foot of the long person form, off screen. The bar
        // that pins it was at first defeated by the site-wide overflow rule on body, which only a
        // real browser shows. Checked here to reuse the sign-in: this app allows five per 15 minutes.
        await page.GotoAsync($"{Fixture.BaseUrl}/people/{focus}/edit");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save changes" });
        foreach (var (width, height) in new[] { (1280, 720), (390, 740) })
        {
            await page.SetViewportSizeAsync(width, height);
            await Expect(save).ToBeInViewportAsync();
        }
    }
}
