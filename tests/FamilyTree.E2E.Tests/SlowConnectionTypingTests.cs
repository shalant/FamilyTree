using System.Threading.Channels;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Found 2026-12-25 behind a "flaky" browser test: on a slow connection the person box wrote its older,
// empty text back over what was being typed after a pick, so "Ida" became "da" or "a".
[Collection("E2E-Typing")]
public class SlowConnectionTypingTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    private const string Password = "CorrectHorseBatteryStaple9!";

    // Signed in, with everything the server sends arriving late, in order, once Delay is set.
    private async Task<IPage> SlowPageAsync(Func<int> lag)
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        var email = $"typing-{Guid.NewGuid():N}@example.com";
        await Fixture.Seeder.CreateLinkedUserAsync(email, Password, rose, family);
        var context = await NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();

        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("input[type='email']").FillAsync(email);
        await page.Locator("input[type='password']").FillAsync(Password);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(Password);
        await page.Locator("form[action='/auth/do-login'] button[type='submit']").ClickAsync();
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync();
        // Everything the server sends arrives this much later, in order.
        await page.RouteWebSocketAsync(new System.Text.RegularExpressions.Regex("_blazor"), socket =>
        {
            var server = socket.ConnectToServer();
            var queue = Channel.CreateUnbounded<(DateTime Due, Action Send)>();
            _ = Task.Run(async () =>
            {
                await foreach (var (due, send) in queue.Reader.ReadAllAsync())
                {
                    if (due - DateTime.UtcNow is { Ticks: > 0 } wait) await Task.Delay(wait);
                    send();
                }
            });
            server.OnMessage(frame => queue.Writer.TryWrite((DateTime.UtcNow.AddMilliseconds(lag()),
                () => { if (frame.Binary is { } bytes) socket.Send(bytes); else socket.Send(frame.Text!); })));
        });
        return page;
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task MovingOnToLastName_TheCursorIsNotPulledBack()
    {
        var delay = 0;
        var page = await SlowPageAsync(() => delay);
        // Registered this late because Playwright throws if a routed socket is closed by leaving the page.
        await page.GotoAsync($"{Fixture.BaseUrl}/people/add");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var first = page.GetByPlaceholder("e.g. Margaret");
        var last = page.GetByPlaceholder("e.g. Rosenberg");
        await Expect(first).ToBeVisibleAsync();

        delay = 600;
        await first.ClickAsync();
        await page.Keyboard.TypeAsync("Clara", new() { Delay = 20 });
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Bloomfield", new() { Delay = 100 });
        await page.WaitForTimeoutAsync(1500);

        Assert.Equal(("Clara", "Bloomfield"), (await first.InputValueAsync(), await last.InputValueAsync()));
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task WhatIsTypedInAPersonBox_StaysThere()
    {
        var delay = 0;
        var page = await SlowPageAsync(() => delay);
        // Registered this late because Playwright throws if a routed socket is closed by leaving the page.
        await page.GotoAsync($"{Fixture.BaseUrl}/people/add");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add relationships" }).ClickAsync();
        var box = page.GetByPlaceholder("Search by name…").Last;

        delay = 250;
        // Pick someone, which empties the box, then carry straight on typing in it.
        await box.ClickAsync();
        await page.Keyboard.TypeAsync("Rose", new() { Delay = 40 });
        await page.GetByRole(AriaRole.Option, new() { Name = "Rose Garden 1930" }).ClickAsync();
        await Expect(page.Locator(".ft-person-chip")).ToContainTextAsync("Rose Garden");
        await Expect(box).ToBeFocusedAsync();
        for (var round = 0; round < 4; round++)
        {
            await box.BlurAsync();
            await box.ClickAsync();
            await page.Keyboard.TypeAsync("Idabel", new() { Delay = 40 });
            await page.WaitForTimeoutAsync(1500);
            Assert.True(await box.InputValueAsync() == "Idabel", $"round {round}: the box holds '{await box.InputValueAsync()}'");
            for (var k = 0; k < 6; k++) await page.Keyboard.PressAsync("Backspace", new() { Delay = 40 });
            await page.WaitForTimeoutAsync(1500);
        }
    }
}
