using FamilyTree.Core.Data;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

/// <summary>Dates typed as they are known (2026-12-24), in a real browser on a phone-sized screen and
/// saved to real SQL Server: bUnit can't see the calendar's popover, or the columns. Isolated collection
/// because it signs in, and /auth/do-login allows five per 15 minutes per address.</summary>
[Collection("E2E-Isolated")]
public class DateEntryTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task TypeAYear_PickADay_AndSeeBothOnThePersonAgain()
    {
        var context = await NewContextAsync(new() { IgnoreHTTPSErrors = true, ViewportSize = new() { Width = 390, Height = 844 } });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(10_000);
        await AuthFlowHelper.RegisterWithoutTreeLinkAsync(page, Fixture.BaseUrl);
        // The helper can return just before the sign-in redirect lands.
        await page.WaitForURLAsync(u => !u.Contains("/register"));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(Fixture.ConnectionString, s => s.EnableRetryOnFailure()).Options);
        await page.GotoAsync($"{Fixture.BaseUrl}/people/add");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var first = $"Dated{Guid.NewGuid():N}"[..12];
        await page.GetByPlaceholder("e.g. Margaret").FillAsync(first);
        await page.GetByPlaceholder("e.g. Rosenberg").FillAsync("Calendar");

        var born = page.GetByLabel("Date of birth", new() { Exact = true });
        await born.FillAsync("the 20s");
        await born.PressAsync("Tab");
        await Expect(page.GetByText("For a decade, give the closest year")).ToBeVisibleAsync();
        await ShotAsync(page, "date-1-unreadable");
        await born.FillAsync("c. 1920");
        await born.PressAsync("Tab");
        await Expect(born).ToHaveValueAsync("about 1920");

        await page.GetByLabel("Date of death", new() { Exact = true }).FillAsync("3/4/1990");
        await page.GetByLabel("Pick date of death from a calendar").ClickAsync();
        var day = page.Locator(".mud-picker-calendar-day:not(.mud-hidden)", new() { HasTextRegex = new("^17$") }).First;
        await Expect(day).ToBeVisibleAsync();
        // Fully faded in, so its place and the picture are the settled ones.
        await Expect(page.Locator(".mud-popover-open")).ToHaveCSSAsync("opacity", "1");
        await ShotAsync(page, "date-2-calendar");
        var box = await page.Locator(".mud-popover-open .mud-picker-static").BoundingBoxAsync();
        box!.X.Should().BeGreaterThanOrEqualTo(0);
        (box.X + box.Width).Should().BeLessThanOrEqualTo(390, "the calendar must fit a phone");
        await day.ClickAsync();
        await Expect(page.GetByLabel("Date of death", new() { Exact = true })).ToHaveValueAsync("March 17, 1990");
        await ShotAsync(page, "date-3-filled");

        await page.GetByRole(AriaRole.Button, new() { Name = "Add person", Exact = true }).ClickAsync();
        await Expect(page.GetByText("added").First).ToBeVisibleAsync();

        var saved = await db.People.AsNoTracking().SingleAsync(p => p.FirstName == first);
        (saved.BirthDate, saved.BirthDatePrecision).Should().Be((new DateOnly(1920, 1, 1), DatePrecision.AboutYear));
        (saved.DeathDate, saved.DeathDatePrecision).Should().Be((new DateOnly(1990, 3, 17), DatePrecision.Day));
        await context.CloseAsync();
    }

    private static async Task ShotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"{name}.png") });
    }
}
