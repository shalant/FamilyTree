using Bunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class MobileControlPanelTests : ComponentTestBase
{
    [Fact]
    public void Hidden_WhenMobilePanelClosed()
    {
        var cut = RenderComponent<MobileControlPanel>();

        cut.Markup.Should().BeEmpty();
    }

    [Fact]
    public void Open_RendersFocusPersonInfoAndStats()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.SetContext(new PersonDto { FirstName = "Doug", LastName = "Rosenberg" }, 12, 4);
        treeContext.ToggleMobilePanel();

        var cut = RenderComponent<MobileControlPanel>();

        cut.Markup.Should().Contain("Doug Rosenberg");
        cut.Markup.Should().Contain("12 people");
        cut.Markup.Should().Contain("4 couples");
    }

    // Zoom in/out are repeatable actions — the panel should stay open so a
    // user can tap either several times in a row.
    [Fact]
    public void ZoomButtons_RequestZoom_AndKeepPanelOpen()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();
        var zoomOutRaised = false;
        var zoomInRaised = false;
        treeContext.OnZoomOutRequested += () => zoomOutRaised = true;
        treeContext.OnZoomInRequested += () => zoomInRaised = true;

        var cut = RenderComponent<MobileControlPanel>();
        var buttons = cut.FindAll(".ft-mobile-panel-btn");
        buttons[0].Click(); // Zoom out
        buttons[1].Click(); // Zoom in

        zoomOutRaised.Should().BeTrue();
        zoomInRaised.Should().BeTrue();
        treeContext.MobilePanelOpen.Should().BeTrue();
    }

    // Center/Reset are one-shot actions — the panel should close afterward,
    // matching the previous Center-tree-only incarnation's behavior.
    [Fact]
    public void CenterButton_RequestsCenterTree_AndClosesPanel()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();
        var raised = false;
        treeContext.OnCenterTreeRequested += () => raised = true;

        var cut = RenderComponent<MobileControlPanel>();
        cut.FindAll(".ft-mobile-panel-btn")[2].Click(); // Center

        raised.Should().BeTrue();
        treeContext.MobilePanelOpen.Should().BeFalse();
    }

    [Fact]
    public void ResetButton_RequestsResetView_AndClosesPanel()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();
        var raised = false;
        treeContext.OnResetViewRequested += () => raised = true;

        var cut = RenderComponent<MobileControlPanel>();
        cut.FindAll(".ft-mobile-panel-btn")[3].Click(); // Reset

        raised.Should().BeTrue();
        treeContext.MobilePanelOpen.Should().BeFalse();
    }

    [Fact]
    public void ViewerWithOneLayout_IsNotOfferedAChoice()
    {
        Services.GetRequiredService<TreeContextService>().ToggleMobilePanel();

        RenderComponent<MobileControlPanel>().FindAll(".ft-mobile-panel-layout").Should().BeEmpty();
    }

    // 2026-12-27: the picker was only in the desktop toolbar, so a relative who said yes to a better
    // layout on a phone was stuck with it.
    [Fact]
    [Trait("Category", "Regression")]
    public void FamilyMemberOnAnImprovedLayout_CanSwitchBack()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        var selector = Services.GetRequiredService<LayoutEngineSelector>();
        selector.UseKept(new(Guid.NewGuid(), new Dictionary<Guid, double>(), 1, 2, new DateTime(2026, 12, 27)));
        treeContext.ToggleMobilePanel();
        var cut = RenderComponent<MobileControlPanel>();
        var options = cut.FindAll(".ft-mobile-panel-layout");
        options.Should().HaveCount(2);
        options[1].GetAttribute("aria-pressed").Should().Be("true");

        options[0].Click();

        selector.Current.Should().Be(selector.Default);
        treeContext.MobilePanelOpen.Should().BeFalse();
    }

    [Fact]
    public void BackdropTap_ClosesPanel()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();

        var cut = RenderComponent<MobileControlPanel>();
        cut.Find(".ft-mobile-panel-backdrop").Click();

        treeContext.MobilePanelOpen.Should().BeFalse();
    }

    // Found on a real phone (2026-10-12): opening dropped the panel in with an
    // animation, but closing unmounted it instantly. It now stays mounted with a
    // --closing class for the close animation, then goes away.
    [Fact]
    [Trait("Category", "Regression")]
    public void Closing_PlaysCloseAnimation_ThenUnmounts()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();
        var cut = RenderComponent<MobileControlPanel>();

        cut.InvokeAsync(treeContext.CloseMobilePanel);

        // Both classes in one assertion: the closing state lasts only CloseAnimationMs, and
        // checking the backdrop as a separate step failed on a slow CI runner (2026-10-24)
        // because the panel had already unmounted between the two lines.
        cut.WaitForAssertion(() =>
        {
            cut.Find(".ft-mobile-panel").ClassList.Should().Contain("ft-mobile-panel--closing");
            cut.Find(".ft-mobile-panel-backdrop").ClassList.Should().Contain("ft-mobile-panel-backdrop--closing");
        });
        cut.WaitForAssertion(() => cut.Markup.Should().BeEmpty(), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ReopeningWhileClosing_KeepsThePanelOpen()
    {
        var treeContext = Services.GetRequiredService<TreeContextService>();
        treeContext.ToggleMobilePanel();
        var cut = RenderComponent<MobileControlPanel>();

        cut.InvokeAsync(treeContext.CloseMobilePanel);
        cut.WaitForAssertion(() => cut.Find(".ft-mobile-panel").ClassList.Should().Contain("ft-mobile-panel--closing"));
        cut.InvokeAsync(treeContext.ToggleMobilePanel);

        cut.WaitForAssertion(() => cut.Find(".ft-mobile-panel").ClassList.Should().NotContain("ft-mobile-panel--closing"));
        Thread.Sleep(MobileControlPanel.CloseAnimationMs + 150);
        cut.FindAll(".ft-mobile-panel").Should().HaveCount(1, "the earlier close must not unmount a reopened panel");
    }
}
