using Bunit;
using FamilyTree.Shared.DTOs.Story;
using FamilyTree.Core.Services;
using FamilyTree.Web.Modules.Admin.Components;
using FamilyTree.Web.Modules.Admin.Pages;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Asked 2026-11-27: Admin tabs load once, so seeing a new invite or problem meant reloading
// the whole page. Refresh rebuilds the showing tab, which loads its data again.
public class AdminRefreshTests : ComponentTestBase
{
    [Fact]
    public async Task Refresh_StartsTheShowingTabOver()
    {
        ComponentFactories.AddStub<DashboardTab>();
        Services.AddSingleton<IStoryService>(new FakeStoryService());
        Services.AddSingleton<IDataCheckService>(new FakeDataCheckService());
        RenderComponent<MudPopoverProvider>();
        var cut = RenderComponent<Admin>();
        var before = cut.FindComponent<Bunit.TestDoubles.Stub<DashboardTab>>().Instance;

        await ClickAsync(cut.Find("button.ft-admin-refresh"));

        cut.FindComponent<Bunit.TestDoubles.Stub<DashboardTab>>().Instance.Should().NotBeSameAs(before);
    }

    // The tab numbers are counted by hand in Admin.razor, so check they land where they say.
    [Fact]
    public async Task OverviewRows_LandOnTheirTabs()
    {
        ComponentFactories.AddStub<DashboardTab>();
        ComponentFactories.AddStub<DeletedTab>();
        ComponentFactories.AddStub<UsersTab>();
        Services.AddSingleton<IStoryService>(new FakeStoryService());
        Services.AddSingleton<IDataCheckService>(new FakeDataCheckService());
        var superUser = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new(System.Security.Claims.ClaimTypes.Role, "SuperUser")], "test"));
        RenderComponent<MudPopoverProvider>();
        var cut = RenderComponent<Admin>(p => p.AddCascadingValue(
            Task.FromResult(new Microsoft.AspNetCore.Components.Authorization.AuthenticationState(superUser))));
        var overview = cut.FindComponent<Bunit.TestDoubles.Stub<DashboardTab>>().Instance.Parameters;
        var (deleted, users) = (overview.Get(x => x.OnOpenDeleted), overview.Get(x => x.OnOpenUsers));

        await cut.InvokeAsync(() => deleted.InvokeAsync());
        cut.WaitForAssertion(() => cut.FindComponents<Bunit.TestDoubles.Stub<DeletedTab>>().Should().ContainSingle());

        await cut.InvokeAsync(() => users.InvokeAsync());
        cut.WaitForAssertion(() => cut.FindComponents<Bunit.TestDoubles.Stub<UsersTab>>().Should().ContainSingle());
    }

    [Fact]
    public void AStoryAwaitingApproval_IsListedUnderTheHill()
    {
        ComponentFactories.AddStub<DashboardTab>();
        var stories = new FakeStoryService();
        stories.All.Add(new StoryDto { Title = "Waiting", IsApproved = false });
        stories.All.Add(new StoryDto { Title = "Shown", IsApproved = true });
        Services.AddSingleton<IStoryService>(stories);
        Services.AddSingleton<IDataCheckService>(new FakeDataCheckService());
        RenderComponent<MudPopoverProvider>();

        var cut = RenderComponent<Admin>();

        cut.Find(".ft-waiting-item__title").TextContent.Should().Be("1 story to approve");
        cut.FindAll(".ft-pagehill__leaf").Should().ContainSingle();
    }
}
