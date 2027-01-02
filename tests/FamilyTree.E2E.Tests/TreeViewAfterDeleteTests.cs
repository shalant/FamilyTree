using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FamilyTree.E2E.Tests;

// Seen live 2026-11-29: after deleting a relative from the side panel, the tree redrew but the
// view stayed where it was, so the signed-in person and most of the family were off screen.
public class TreeViewAfterDeleteTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    [Trait("Category", "Regression")]
    public async Task DeletingARelative_LeavesTheFocusPersonWhereTheyWere()
    {
        var familyId = await Fixture.Seeder.CreateFamilyAsync();
        var parent = await Fixture.Seeder.CreatePersonAsync("Pat", "Mover", familyId);
        // Sorts before the focus person, so is drawn to their left; removing them moves the rest.
        var sibling = await Fixture.Seeder.CreatePersonAsync("Aaron", "Mover", familyId);
        var focus = await Fixture.Seeder.CreatePersonAsync("Zoe", "Mover", familyId);
        await Fixture.Seeder.CreateParentLinkAsync(parent, sibling);
        await Fixture.Seeder.CreateParentLinkAsync(parent, focus);
        var email = $"tree-view-{Guid.NewGuid():N}@example.com";
        const string password = "CorrectHorseBatteryStaple9!";
        await Fixture.Seeder.CreateLinkedUserAsync(email, password, focus, familyId, isAdmin: true);

        var page = await NewPageAsync();
        await page.GotoAsync(Fixture.BaseUrl);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.GetByPlaceholder("your@email.com").FillAsync(email);
        await page.GetByPlaceholder("Your password").FillAsync(password);
        await Expect(page.Locator("input[name='email']")).ToHaveValueAsync(email);
        await Expect(page.Locator("input[name='password']")).ToHaveValueAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var nodes = page.Locator(".person-node");
        await Expect(nodes).ToHaveCountAsync(3);
        // The canvas is revealed once its default view has been applied.
        await Expect(page.Locator("#ft-viewport")).ToHaveCSSAsync("opacity", "1");
        var focusNode = page.Locator(".person-node[title^='Zoe']");
        var before = (await focusNode.BoundingBoxAsync())!;

        await page.Locator(".person-node[title^='Aaron']").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await Expect(nodes).ToHaveCountAsync(2);
        await page.WaitForTimeoutAsync(1000); // let the redraw and any move animation finish

        var after = (await focusNode.BoundingBoxAsync())!;
        Assert.InRange(after.X, before.X - 3, before.X + 3);
        Assert.InRange(after.Y, before.Y - 3, before.Y + 3);

        // Opening a branch slides people from where they were, rather than jumping (2027-01-01).
        var moved = await page.EvaluateAsync<int>("""
            async () => {
                const canvas = await import('/js/canvas-interaction.js?v=15');
                const node = document.querySelector('.person-node');
                canvas.holdPlaces();
                node.style.left = (parseFloat(node.style.left) + 100) + 'px';
                canvas.glide();
                return node.getAnimations().filter(a => a.effect.getKeyframes().some(k => k.translate)).length;
            }
            """);
        Assert.Equal(1, moved);
    }
}
