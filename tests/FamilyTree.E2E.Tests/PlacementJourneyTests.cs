using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Every way through the sign-up questions that InviteeJourneyTests doesn't walk, on a phone, as
// production runs it (2026-12-24). Five sign-ins, which is all this app process allows: a new test
// that signs in needs another collection.
[Collection("E2E-Placement")]
public class PlacementJourneyTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    private const string Password = "CorrectHorseBatteryStaple9!";

    private async Task<IPage> PhoneAsync()
    {
        var context = await NewContextAsync(new()
        {
            IgnoreHTTPSErrors = true, ViewportSize = new() { Width = 390, Height = 844 }, IsMobile = true, HasTouch = true,
        });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        page.PageError += (_, error) => Console.WriteLine($"[browser page error] {error}");
        return page;
    }

    private static async Task ShotAsync(IPage page, string name)
    {
        var dir = Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS");
        if (string.IsNullOrWhiteSpace(dir)) return;
        await page.WaitForTimeoutAsync(600);   // let fades finish; pictures only
        await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"place-{name}.png") });
    }

    private static async Task RegisterAsync(IPage page, string url, string first, string last)
    {
        await page.GotoAsync(url);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("e.g. Jane").FillAsync(first);
        await page.GetByPlaceholder("e.g. Smith").FillAsync(last);
        await page.GetByPlaceholder("Minimum 10 characters").FillAsync(Password);
        await page.GetByPlaceholder("Re-enter your password").FillAsync(Password);
        await page.Keyboard.PressAsync("Tab");
        await page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
    }

    private static Task PressAsync(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();

    private static async Task ChooseAsync(IPage page, string placeholder, string option)
    {
        await page.GetByPlaceholder(placeholder).ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).ClickAsync();
        await PressAsync(page, "Continue");
    }

    private static async Task DescribeAsync(IPage page, string words)
    {
        await page.Locator(".mud-dialog textarea").First.FillAsync(words);
        await PressAsync(page, "Continue");
    }

    private static async Task OnTheTreeAsync(IPage page, string initials)
    {
        await page.WaitForURLAsync(u => !u.Contains("/register"));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator(".person-node").Filter(new() { HasText = initials }).First).ToBeVisibleAsync(new() { Timeout = 15_000 });
    }

    private async Task<(Guid Family, Guid Rose, string Email, string Url)> InvitedAsync(string who)
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        await Fixture.Seeder.CreatePersonAsync("Aaron", "Aardvark", family);   // first in the alphabet, related to nobody
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        var mark = await Fixture.Seeder.CreatePersonAsync("Mark", "Garden", family, new DateOnly(1955, 1, 1));
        await Fixture.Seeder.CreateParentLinkAsync(rose, mark);
        var email = $"{who}-{Guid.NewGuid():N}@example.com";
        var invite = await Fixture.Seeder.CreateUserInviteAsync(email, family);
        return (family, rose, email, $"{Fixture.BaseUrl}/register?invite={invite}");
    }

    [Fact]
    public async Task AGranddaughter_SaysHowSheFits_SeesTheTree_AndTheOwnerPlacesHer()
    {
        var (family, _, email, url) = await InvitedAsync("willa");
        var page = await PhoneAsync();
        await RegisterAsync(page, url, "Willa", "Garden");
        await PressAsync(page, "No, I'm not");
        await PressAsync(page, "Yes, I do");
        await ChooseAsync(page, "Select a person…", "Rose Garden");
        await page.GetByPlaceholder("Select a relationship…").ClickAsync();
        await ShotAsync(page, "1-relationships");
        await page.GetByRole(AriaRole.Option, new() { Name = "Another relative, or not sure" }).ClickAsync();
        await PressAsync(page, "Continue");
        await Expect(page.GetByText("How are you related to Rose Garden?")).ToBeVisibleAsync();
        await ShotAsync(page, "2-own-words");
        await DescribeAsync(page, "I'm her granddaughter, through her son Mark");
        await Expect(page.GetByText("We'll find your place and add you.")).ToBeVisibleAsync();
        await ShotAsync(page, "3-thanks");
        await PressAsync(page, "Done");

        await OnTheTreeAsync(page, "RG");
        Assert.Contains("focus=", page.Url);
        await Expect(page.GetByText("We're finding your place on the tree.")).ToBeVisibleAsync();
        await Expect(page.Locator(".mud-dialog")).ToHaveCountAsync(0);
        await ShotAsync(page, "4-tree");
        Assert.Equal(3, (await Fixture.Seeder.GetPeopleAsync(family)).Count);   // nobody was added

        // The owner, on a phone too.
        var owner = $"owner-{Guid.NewGuid():N}@example.com";
        var doug = await Fixture.Seeder.CreatePersonAsync("Dana", "Owner", family);
        await Fixture.Seeder.MakeSuperUserAsync(await Fixture.Seeder.CreateLinkedUserAsync(owner, Password, doug, family));
        await Fixture.Seeder.CreatePersonAsync("Willa", "Garden", family);
        var admin = await PhoneAsync();
        await admin.GotoAsync(Fixture.BaseUrl);
        await admin.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await admin.Locator("input[type='email']").FillAsync(owner);
        await admin.Locator("input[type='password']").FillAsync(Password);
        await Expect(admin.Locator("input[name='email']")).ToHaveValueAsync(owner);
        await Expect(admin.Locator("input[name='password']")).ToHaveValueAsync(Password);
        await admin.Locator("form[action='/auth/do-login'] button[type='submit']").ClickAsync();
        await Expect(admin.Locator(".person-node").First).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await admin.GotoAsync($"{Fixture.BaseUrl}/admin");
        await admin.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var accounts = admin.Locator(".ft-hill--teal .ft-hill__head");
        await Expect(accounts).ToContainTextAsync("1 waiting to be placed");
        await accounts.ClickAsync();
        var waiting = admin.Locator(".ft-waiting");
        await Expect(waiting).ToContainTextAsync("I'm her granddaughter, through her son Mark");
        await waiting.ScrollIntoViewIfNeededAsync();
        await ShotAsync(admin, "5-owner");
        var box = await waiting.BoundingBoxAsync();
        Assert.True(box!.X >= 0 && box.X + box.Width <= 390, $"The waiting list spans x {box.X:0}..{box.X + box.Width:0} on a 390px screen.");
        await waiting.GetByPlaceholder("Join to someone…").ClickAsync();
        await admin.GetByRole(AriaRole.Option, new() { Name = "Willa Garden", Exact = true }).ClickAsync();
        await Expect(waiting).ToHaveCountAsync(0);

        await page.GotoAsync(Fixture.BaseUrl);
        await OnTheTreeAsync(page, "WG");
        await Expect(page.GetByText("finding your place")).ToHaveCountAsync(0);
        Assert.NotEmpty(email);
    }

    [Fact]
    public async Task SomeoneWhoSkips_SeesTheConnectedTree_AndCanAnswerLater()
    {
        var (_, _, _, url) = await InvitedAsync("skip");
        var page = await PhoneAsync();
        await RegisterAsync(page, url, "Sam", "Elsewhere");
        await PressAsync(page, "Skip for now");

        await OnTheTreeAsync(page, "RG");   // not Aaron Aardvark, who comes first but knows nobody
        await Expect(page.GetByText("You're not on the tree yet.")).ToBeVisibleAsync();
        await Expect(page.Locator(".mud-dialog")).ToHaveCountAsync(0);
        await ShotAsync(page, "6-skipped");

        await PressAsync(page, "Find your place");
        await PressAsync(page, "No, I'm not");
        await PressAsync(page, "Yes, I do");
        await ChooseAsync(page, "Select a person…", "Mark Garden");
        await ChooseAsync(page, "Select a relationship…", "Another relative, or not sure");
        await DescribeAsync(page, "His cousin");
        await PressAsync(page, "Done");
        await Expect(page.GetByText("We're finding your place on the tree.")).ToBeVisibleAsync();

        // A later visit doesn't ask again.
        await page.GotoAsync(Fixture.BaseUrl);
        await OnTheTreeAsync(page, "MG");
        await page.WaitForTimeoutAsync(1_000);
        await Expect(page.Locator(".mud-dialog")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task SomeoneAlreadyOnTheTree_PicksThemselves()
    {
        var (family, _, _, url) = await InvitedAsync("mark");
        var page = await PhoneAsync();
        await RegisterAsync(page, url, "Mark", "Garden");
        await Expect(page.GetByText("Is this you?")).ToBeVisibleAsync();
        await ShotAsync(page, "7-is-this-you");
        await page.GetByRole(AriaRole.Button, new() { Name = "Yes, I'm Mark Garden" }).ClickAsync();
        await OnTheTreeAsync(page, "MG");
        await Expect(page.GetByText("You're not on the tree yet.")).ToHaveCountAsync(0);
        Assert.Equal(3, (await Fixture.Seeder.GetPeopleAsync(family)).Count);
    }

    // The older story invite, about someone not on the tree: both the subject and the newcomer.
    [Fact]
    public async Task AStoryAboutSomeoneNotOnTheTree_AsksAboutThemThenTheNewcomer()
    {
        var (family, rose, _, _) = await InvitedAsync("unused");
        var inviter = await Fixture.Seeder.CreateLinkedUserAsync($"inviter-{Guid.NewGuid():N}@example.com", Password, rose, family);
        var token = await Fixture.Seeder.CreateStoryInviteAsync($"story-{Guid.NewGuid():N}@example.com", inviter, "Bill Small");
        var page = await PhoneAsync();
        await page.GotoAsync($"{Fixture.BaseUrl}/story/respond/{token}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("So we know who to thank").FillAsync("Willa");
        await page.GetByPlaceholder("Share what you remember...").FillAsync("Bill taught me chess.");
        await page.Keyboard.PressAsync("Tab");
        await PressAsync(page, "Share this memory");
        var link = await page.GetByRole(AriaRole.Link, new() { Name = "Create a free account" }).GetAttributeAsync("href");

        await RegisterAsync(page, new Uri(new Uri(Fixture.BaseUrl), link!).ToString(), "Willa", "Small");
        await Expect(page.GetByText("Is Bill Small already on this family tree?")).ToBeVisibleAsync();
        await PressAsync(page, "No");
        await PressAsync(page, "Yes");
        await ChooseAsync(page, "Select a person…", "Rose Garden");
        await ChooseAsync(page, "Select a relationship…", "Another relative, or not sure");
        await Expect(page.GetByText("How is Bill Small related to Rose Garden?")).ToBeVisibleAsync();
        await DescribeAsync(page, "Her cousin");

        await PressAsync(page, "No, I'm not");
        await PressAsync(page, "Yes, I do");
        await ChooseAsync(page, "Select a person…", "Mark Garden");
        await ChooseAsync(page, "Select a relationship…", "Another relative, or not sure");
        await DescribeAsync(page, "Bill was my father");
        await PressAsync(page, "Done");
        await OnTheTreeAsync(page, "MG");
        Assert.Equal(3, (await Fixture.Seeder.GetPeopleAsync(family)).Count);
    }
}
