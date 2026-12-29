using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Five sign-ins, all that one app process allows: another test here needs its own collection.
[Collection("E2E-Stories")]
public class StoryPagesTests(InviteOnlyAppFixture fixture) : E2eTestBase(fixture)
{
    private const string Password = "CorrectHorseBatteryStaple9!";

    private static async Task ShotAsync(IPage page, string name)
    {
        var dir = Environment.GetEnvironmentVariable("FAMILYTREE_E2E_SCREENSHOTS");
        if (string.IsNullOrWhiteSpace(dir)) return;
        await page.WaitForTimeoutAsync(500);   // let fades finish; pictures only
        await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"story-{name}.png") });
    }

    private async Task<IPage> SignInAsync(string email, bool phone)
    {
        var context = await NewContextAsync(new()
        {
            IgnoreHTTPSErrors = true, IsMobile = phone, HasTouch = phone,
            ViewportSize = phone ? new() { Width = 390, Height = 844 } : new() { Width = 1300, Height = 800 },
        });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("input[type='email']").FillAsync(email);
        await page.Locator("input[type='password']").FillAsync(Password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(Password);
        await page.Locator("form[action='/auth/do-login'] button[type='submit']").ClickAsync();
        await Expect(page.Locator(".person-node").First).ToBeVisibleAsync();
        return page;
    }

    private static ILocator Dialog(IPage page) => page.Locator(".mud-dialog").Last;

    private async Task<(Guid Family, IPage Page)> FamilyAsync(bool phone)
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        await Fixture.Seeder.CreatePersonAsync("Viktor", "Stone", family, new DateOnly(1931, 1, 1));
        for (var i = 0; i < 30; i++) await Fixture.Seeder.CreatePersonAsync($"Person{i:00}", "Garden", family);
        await Fixture.Seeder.CreateStoryAsync(rose, "Arriving early", string.Join(" ", Enumerable.Repeat("One day she walked home.", 40)));
        var email = $"author-{Guid.NewGuid():N}@example.com";
        await Fixture.Seeder.CreateLinkedUserAsync(email, Password, rose, family);
        return (family, await SignInAsync(email, phone));
    }

    // Found live 2026-12-24: a name typed quickly lost its first letters, and leaving the box with Tab
    // cleared it without a word, so the author gave up and said the person wasn't on the tree.
    // A redraw still on its way from the server can empty a box just after it is filled
    // (seen as "Title and story are both required"), so fill until the words stay.
    private static async Task FillAndKeepAsync(IPage page, ILocator box, string words)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await box.FillAsync(words);
            await page.WaitForTimeoutAsync(500);
            if (await box.InputValueAsync() == words) return;
        }
        await Expect(box).ToHaveValueAsync(words);
    }

    [Theory]
    [Trait("Category", "Regression")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStory_IsWritten_ThenReadOnItsOwnPage(bool phone)
    {
        var name = phone ? "phone" : "desktop";
        var (family, page) = await FamilyAsync(phone);
        await page.GotoAsync($"{Fixture.BaseUrl}/stories");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await ShotAsync(page, $"{name}-1-list");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add story" }).ClickAsync();
        var boxes = Dialog(page).GetByPlaceholder("Search by name…");

        await boxes.First.ClickAsync();
        await page.Keyboard.TypeAsync("Victor");   // spelled another way: nobody matches
        await Expect(boxes.First).ToHaveValueAsync("Victor");
        await Expect(page.GetByText("Add “Victor” as someone new")).ToBeVisibleAsync();
        await ShotAsync(page, $"{name}-2-nobody");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByText("“Victor” isn't chosen yet.")).ToBeVisibleAsync();
        await Expect(boxes.First).ToHaveValueAsync("Victor");

        await boxes.First.FillAsync("Viktor Stone");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Viktor Stone 1931" })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(Dialog(page).Locator(".ft-person-chip")).ToContainTextAsync("Viktor Stone");

        // Someone else in it, who is new to the tree.
        await boxes.First.ClickAsync();
        await page.GetByText("Add someone new", new() { Exact = true }).ClickAsync();
        await Expect(Dialog(page).GetByLabel("First name")).ToBeVisibleAsync();
        await Dialog(page).GetByLabel("First name").FillAsync("Nina");
        await Dialog(page).GetByLabel("Last name").FillAsync("Stone");
        await Dialog(page).GetByPlaceholder("Search by name…").ClickAsync();
        await page.Keyboard.TypeAsync("Viktor");
        await page.GetByRole(AriaRole.Option, new() { Name = "Viktor Stone 1931" }).ClickAsync();
        await Dialog(page).GetByPlaceholder("Choose how").ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = "Married to, or partner of, Viktor" }).ClickAsync();
        await ShotAsync(page, $"{name}-3-quick-add");
        await Dialog(page).GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await Expect(page.Locator(".ft-person-chip").Filter(new() { HasText = "Nina Stone" })).ToContainTextAsync("new");
        Assert.DoesNotContain(await Fixture.Seeder.GetPeopleAsync(family), p => p.FirstName == "Nina");
        await page.WaitForTimeoutAsync(700);   // long enough for focus to return and a list to open on its own
        await Expect(page.Locator(".mud-popover-open")).ToHaveCountAsync(0);

        // Taking off who it is about leaves the others on screen (found live 2026-12-24).
        await Dialog(page).Locator(".ft-person-chip").Filter(new() { HasText = "Viktor Stone" }).Locator("button").ClickAsync();
        await Expect(Dialog(page).Locator(".ft-person-chip").Filter(new() { HasText = "Nina Stone" })).ToBeVisibleAsync();
        await Dialog(page).GetByRole(AriaRole.Textbox, new() { Name = "Who is this story about?" }).ClickAsync();
        await page.Keyboard.TypeAsync("Viktor Stone");
        await page.GetByRole(AriaRole.Option, new() { Name = "Viktor Stone 1931" }).ClickAsync();

        await FillAndKeepAsync(page, Dialog(page).GetByLabel("Title"), "Across the lake");
        await FillAndKeepAsync(page, Dialog(page).Locator("textarea").First, "They crossed at dawn.\n\nViktor rowed all day.");
        await ShotAsync(page, $"{name}-4-filled");
        await Dialog(page).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Across the lake" });
        await Expect(heading).ToBeVisibleAsync();
        await Expect(page.Locator(".mud-dialog")).ToHaveCountAsync(0);
        await Expect(page.Locator(".ft-story-meta")).ToContainTextAsync("Viktor Stone, Nina Stone");
        await ShotAsync(page, $"{name}-5-story");
        Assert.Contains("/stories/", page.Url);
        Assert.Single(await Fixture.Seeder.GetPeopleAsync(family), p => p.FirstName == "Nina");

        // The author can put a mistake right.
        await page.GetByRole(AriaRole.Button, new() { Name = "Edit story" }).ClickAsync();
        await FillAndKeepAsync(page, Dialog(page).GetByLabel("Title"), "Across the lake by boat");
        await Dialog(page).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Across the lake by boat" })).ToBeVisibleAsync();

        // Tagged from the page itself, and named people in the text are links.
        await Expect(page.Locator(".ft-story-body a")).ToHaveTextAsync("Viktor");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tag people" }).ClickAsync();
        await page.Locator(".ft-story-tags").GetByPlaceholder("Search by name…").ClickAsync();
        await page.Keyboard.TypeAsync("Person07");
        await page.GetByRole(AriaRole.Option, new() { Name = "Person07 Garden" }).ClickAsync();
        await Expect(page.Locator(".ft-story-meta")).ToContainTextAsync("Person07 Garden");
        await ShotAsync(page, $"{name}-8-tagging");
        await page.GetByRole(AriaRole.Button, new() { Name = "Done tagging" }).ClickAsync();
        await page.ReloadAsync();
        await Expect(page.Locator(".ft-story-meta")).ToContainTextAsync("Person07 Garden");

        await page.GetByRole(AriaRole.Link, new() { Name = "All stories" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Arriving early" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Arriving early" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Edit story" })).ToHaveCountAsync(0);
        var wide = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - innerWidth");
        Assert.True(wide <= 0, $"The story page is {wide}px wider than the screen.");

        // Back on the list, the story is a row under the hill.
        await page.GotoAsync($"{Fixture.BaseUrl}/stories");
        await Expect(page.Locator("a.ft-story-row", new() { HasText = "Viktor Stone" }).First).ToBeVisibleAsync();
        await ShotAsync(page, $"{name}-11-list-row");
    }

    // Found live 2026-12-25: a story about a typed name had no way to add anyone.
    [Fact]
    [Trait("Category", "Regression")]
    public async Task AStoryAboutATypedName_IsPutOnSomeone_AndOthersTagged()
    {
        var family = await Fixture.Seeder.CreateFamilyAsync();
        var rose = await Fixture.Seeder.CreatePersonAsync("Rose", "Garden", family, new DateOnly(1930, 1, 1));
        await Fixture.Seeder.CreatePersonAsync("Jacob", "Stone", family, new DateOnly(1901, 1, 1));
        var email = $"author-{Guid.NewGuid():N}@example.com";
        var author = await Fixture.Seeder.CreateLinkedUserAsync(email, Password, rose, family);
        var story = await Fixture.Seeder.CreateUnlinkedStoryAsync(author, "Jacob", "The bakery", "Jacob opened it with Rose.");
        var page = await SignInAsync(email, phone: false);
        await page.GotoAsync($"{Fixture.BaseUrl}/stories/{story}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await page.GetByRole(AriaRole.Button, new() { Name = "Edit story" }).ClickAsync();
        await ShotAsync(page, "desktop-9-typed-name");
        await Dialog(page).GetByRole(AriaRole.Textbox, new() { Name = "Who is this story about?" }).ClickAsync();
        await page.Keyboard.TypeAsync("Jacob");
        await page.GetByRole(AriaRole.Option, new() { Name = "Jacob Stone 1901" }).ClickAsync();
        await Expect(Dialog(page).Locator(".ft-person-chip")).ToHaveCountAsync(1);   // the first box has gone
        await Dialog(page).GetByRole(AriaRole.Textbox, new() { Name = "Anyone else in this story?" }).ClickAsync();
        await page.Keyboard.TypeAsync("Rose");
        await page.GetByRole(AriaRole.Option, new() { Name = "Rose Garden 1930" }).ClickAsync();
        await Expect(Dialog(page).Locator(".ft-person-chip")).ToHaveCountAsync(2);
        await ShotAsync(page, "desktop-10-chosen");
        await Dialog(page).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Expect(page.Locator(".ft-story-meta")).ToContainTextAsync("Jacob Stone, Rose Garden");
    }

    // Asked for 2026-12-24: a new wife and her children in one go.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ANewMothersChildren_AreAddedFromTheChildrenBox(bool phone)
    {
        var name = phone ? "phone" : "desktop";
        var (family, page) = await FamilyAsync(phone);
        await page.GotoAsync($"{Fixture.BaseUrl}/people/add");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("e.g. Margaret").FillAsync("Clara");
        await page.GetByPlaceholder("e.g. Rosenberg").FillAsync("Bloom");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add relationships" }).ClickAsync();
        var children = page.GetByPlaceholder("Search by name…").Last;
        await page.GetByPlaceholder("Search by name…").Nth(1).ClickAsync();
        await page.Keyboard.TypeAsync("Viktor");
        await page.GetByRole(AriaRole.Option, new() { Name = "Viktor Stone 1931" }).ClickAsync();

        foreach (var child in new[] { "Noah", "Ida", "Ben" })
        {
            await children.ClickAsync();
            if (child == "Noah")
            {
                await Expect(page.GetByText("Add someone new", new() { Exact = true })).ToBeVisibleAsync();
                await ShotAsync(page, $"{name}-6-children");
            }
            await page.Keyboard.TypeAsync(child);
            await page.GetByText($"Add “{child}” as someone new").ClickAsync();
            await Expect(Dialog(page).GetByLabel("First name")).ToHaveValueAsync(child);
            await Expect(Dialog(page).GetByLabel("Last name")).ToHaveValueAsync("Bloom");
            await Dialog(page).GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
            await Expect(page.Locator(".ft-person-chip").Filter(new() { HasText = $"{child} Bloom" })).ToBeVisibleAsync();
            await Expect(page.Locator(".mud-dialog")).ToHaveCountAsync(0);
        }
        // Changed their mind about one.
        await page.Locator(".ft-person-chip").Filter(new() { HasText = "Ben Bloom" }).Locator("button").ClickAsync();
        // Noah is Viktor's too; Ida is left as Clara's alone.
        await page.GetByLabel("Noah Bloom is also Viktor Stone's child").CheckAsync();
        await Expect(page.GetByLabel("Ida Bloom is also Viktor Stone's child")).Not.ToBeCheckedAsync();
        await ShotAsync(page, $"{name}-7-chips");
        Assert.Equal(32, (await Fixture.Seeder.GetPeopleAsync(family)).Count);   // nobody yet

        await page.GetByRole(AriaRole.Button, new() { Name = "Add person", Exact = true }).Last.ClickAsync();
        await page.WaitForURLAsync(u => u.EndsWith("/people"));
        var people = await Fixture.Seeder.GetPeopleAsync(family);
        Assert.Equal(35, people.Count);
        var clara = people.Single(p => p.FirstName == "Clara");
        Assert.Equal(["Ida", "Noah"], (await Fixture.Seeder.GetChildrenAsync(clara.Id)).Select(p => p.FirstName).Order());
        var viktor = people.Single(p => p.FirstName == "Viktor");
        Assert.Equal(["Noah"], (await Fixture.Seeder.GetChildrenAsync(viktor.Id)).Select(p => p.FirstName));
    }
}
