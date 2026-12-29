using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// What a tab already open sees during a deploy (2026-12-25). The outage is faked: the reconnect
// card is switched on by hand, as Blazor does, and /health answers 502 as App Service does.
public class UpdatingScreenTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task WhileTheServerRestarts_SaysItIsUpdating_AndReloadsWhenItIsBack()
    {
        var page = await NewPageAsync();
        await page.GotoAsync($"{Fixture.BaseUrl}/about/layouts");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var status = 502;
        await page.RouteAsync("**/health", route => route.FulfillAsync(new() { Status = status }));

        await page.EvaluateAsync("""
            () => {
                window.ftBeforeReload = true;
                document.getElementById('blazor-error-ui').style.display = 'block';
                document.getElementById('components-reconnect-modal').classList.add('components-reconnect-show');
            }
            """);

        await Expect(page.GetByText("ArborKin is updating")).ToBeVisibleAsync();
        await Expect(page.GetByText("Reconnecting…")).ToBeHiddenAsync();
        await Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();

        status = 200;
        await page.WaitForFunctionAsync("() => !window.ftBeforeReload", null, new() { Timeout = 15_000 });
    }
}
