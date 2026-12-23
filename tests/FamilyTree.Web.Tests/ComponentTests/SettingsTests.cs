using Bunit;
using Microsoft.Extensions.DependencyInjection;
using FamilyTree.Web.Modules.Pages;
using FamilyTree.Web.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// The viewer's look settings (2026-12-21): leaves or plain circles, and how loud the decade labels are.
public class SettingsTests : ComponentTestBase
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "FamilyTree.Web", .. parts]));

    [Fact]
    public async Task Defaults_AreLeavesOn_AndFaintYears()
    {
        var prefs = new ViewPreferences(JSInterop.JSRuntime);
        await prefs.InitAsync();

        prefs.Leaves.Should().BeTrue("the leaves are the default look");
        prefs.Years.Should().Be(YearLabels.Faint, "the years are barely there by default");
    }

    [Fact]
    public async Task SavedChoices_AreReadBack()
    {
        JSInterop.Setup<string?>("localStorage.getItem", ViewPreferences.LeavesKey).SetResult("off");
        JSInterop.Setup<string?>("localStorage.getItem", ViewPreferences.YearsKey).SetResult("off");
        var prefs = new ViewPreferences(JSInterop.JSRuntime);

        await prefs.InitAsync();

        prefs.Leaves.Should().BeFalse();
        prefs.Years.Should().Be(YearLabels.Hidden);
    }

    [Fact]
    public async Task ChangingAChoice_SavesIt_AndAppliesItToThePage()
    {
        var prefs = new ViewPreferences(JSInterop.JSRuntime);

        await prefs.SetLeavesAsync(false);
        await prefs.SetYearsAsync(YearLabels.Clear);

        JSInterop.Invocations["localStorage.setItem"].Should().Contain(i => i.Arguments[0]!.ToString() == "ft-leaves" && i.Arguments[1]!.ToString() == "off");
        JSInterop.Invocations["localStorage.setItem"].Should().Contain(i => i.Arguments[0]!.ToString() == "ft-years" && i.Arguments[1]!.ToString() == "clear");
        JSInterop.Invocations["ftSetViewPrefs"].Last().Arguments.Should().Equal("off", "clear", "on");
    }

    [Fact]
    public void SettingsPage_ShowsBothChoices()
    {
        var cut = RenderComponent<Settings>();

        cut.Markup.Should().Contain("Leaves").And.Contain("Years down the side");
        cut.Markup.Should().Contain("Hidden").And.Contain("Faint").And.Contain("Clear");
    }

    [Fact]
    public void TurningLeavesOff_FromThePage_SavesThePlainLook()
    {
        var cut = RenderComponent<Settings>();
        var prefs = Services.GetRequiredService<ViewPreferences>();

        cut.Find("input[type=checkbox]").Change(false);

        cut.WaitForAssertion(() => prefs.Leaves.Should().BeFalse());
    }

    [Fact]
    public void Css_HidesAndDimsTheYears_AndPutsDiscsBackForThePlainLook()
    {
        var css = Read("wwwroot", "css", "app.css");

        css.Should().Contain("html[data-years=\"off\"] .ft-band-label { display: none; }");
        css.Should().Contain("html[data-years=\"faint\"] .ft-band-label");
        css.Should().Contain("html[data-leaves=\"off\"] .person-node--leaf:not(.person-node--focus)");
        css.Should().Contain("html[data-leaves=\"off\"] .person-bird { display: none; }");
    }

    [Fact]
    public void ThePlainLook_TurnsOffTheBreeze_AndTheGrowIn_BeforeFirstPaint()
    {
        Read("wwwroot", "js", "ftUtils.js").Should().Contain("getAttribute('data-leaves') === 'off'");
        var intro = Read("wwwroot", "js", "leaf-intro.js");
        intro.Should().Contain("ft-leaves").And.Contain("leaves === 'off' || motion === 'off'");
    }

    [Fact]
    public async Task GentleMotion_IsOnByDefault_CanBeSavedOff_AndIsAppliedToThePage()
    {
        var prefs = new ViewPreferences(JSInterop.JSRuntime);
        await prefs.InitAsync();
        prefs.Motion.Should().BeTrue();

        await prefs.SetMotionAsync(false);

        JSInterop.Invocations["localStorage.setItem"].Should().Contain(i => i.Arguments[0]!.ToString() == "ft-motion" && i.Arguments[1]!.ToString() == "off");
        JSInterop.Invocations["ftSetViewPrefs"].Last().Arguments[2].Should().Be("off");
    }

    [Fact]
    public async Task ASavedStillTree_IsReadBack()
    {
        JSInterop.Setup<string?>("localStorage.getItem", ViewPreferences.MotionKey).SetResult("off");
        var prefs = new ViewPreferences(JSInterop.JSRuntime);

        await prefs.InitAsync();

        prefs.Motion.Should().BeFalse();
    }

    [Fact]
    public void TheStillTree_StopsTheBreeze_TheGrowIn_AndTheLoadingAnimation()
    {
        Read("wwwroot", "js", "ftUtils.js").Should().Contain("getAttribute('data-motion') === 'off'");
        Read("wwwroot", "js", "leaf-intro.js").Should().Contain("motion === 'off'");
        var css = Read("wwwroot", "css", "app.css");
        css.Should().Contain("html[data-motion=\"off\"] .ft-loading-nodes path");
        css.Should().Contain("html[data-motion=\"off\"] .person-bird");
    }

    [Fact]
    public void SettingsPage_OffersGentleMotion()
    {
        RenderComponent<Settings>().Markup.Should().Contain("Gentle motion");
    }
}
