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
