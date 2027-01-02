using Bunit;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class TreeLoadingSurfaceTests : ComponentTestBase
{
    // Home.razor and App.razor's pre-circuit splash both render this, so the wait before and
    // after the circuit connects looks like one. It has to stay static markup (no services,
    // no JS) to render in App.razor's non-interactive shell.
    [Fact]
    public void Renders_AsAnAnnouncedStatus_WithTheSketchAndAMessage()
    {
        var cut = RenderComponent<TreeLoadingSurface>();

        cut.Find(".ft-loading-surface").GetAttribute("role").Should().Be("status");
        cut.Find(".ft-loading-text").TextContent.Should().Be("Opening your tree");
        cut.FindAll(".ft-loading-nodes path").Should().HaveCount(7);
        cut.Find(".ft-loading-vine").GetAttribute("aria-hidden").Should().Be("true");
        cut.Find("svg").GetAttribute("aria-hidden").Should().Be("true");
    }

    // 2026-12-21: the wait has motion. Leaves wear the app's leaf colours and are staggered; lines draw
    // themselves; the second surface (Home, after the splash) must not replay the grow-in.
    [Fact]
    public void LeavesAreStaggeredAndTinted_AndLinesCanDrawThemselves()
    {
        var cut = RenderComponent<TreeLoadingSurface>();

        cut.FindAll(".ft-loading-nodes path").Select(p => p.GetAttribute("style")).Should().OnlyHaveUniqueItems();
        cut.FindAll(".ft-loading-nodes path").Select(p => p.ClassList.First(c => c.StartsWith('t') && c.Length == 2)).Distinct().Should().HaveCount(5);
        cut.FindAll(".ft-loading-lines path").Should().OnlyContain(p => p.GetAttribute("pathLength") == "1");
        cut.Find(".ft-loading-surface").ClassList.Should().NotContain("ft-loading-surface--resumed");
    }

    // The hills are drawn twice, here to rise and in an image for the canvas. If one changes alone
    // they jump when the tree arrives.
    [Theory]
    [InlineData("hills-day.svg")]
    [InlineData("hills-night.svg")]
    public void TheRisingHills_HaveTheShapesOfTheCanvasHills(string image)
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "FamilyTree.Web", "wwwroot", "images", image));
        var canvas = System.Text.RegularExpressions.Regex.Matches(svg, " d=\"([^\"]+)\"").Select(m => m.Groups[1].Value);

        var loading = RenderComponent<TreeLoadingSurface>().FindAll(".ft-loading-hills path").Select(p => p.GetAttribute("d"));

        loading.Should().Equal(canvas);
    }

    [Fact]
    public void WhenResumed_TheGrowInIsSkipped()
    {
        var cut = RenderComponent<TreeLoadingSurface>(p => p.Add(x => x.Resumed, true));

        cut.Find(".ft-loading-surface").ClassList.Should().Contain("ft-loading-surface--resumed");
    }

    [Fact]
    public void Quiet_IsMarkedOnlyWhenAskedFor()
    {
        RenderComponent<TreeLoadingSurface>().Find(".ft-loading-surface")
            .ClassList.Should().NotContain("ft-loading-surface--quiet");
        RenderComponent<TreeLoadingSurface>(p => p.Add(x => x.Quiet, true)).Find(".ft-loading-surface")
            .ClassList.Should().Contain("ft-loading-surface--quiet");
    }

    [Fact]
    public void TheMotionCss_StopsForReducedMotion_AndTheReconnectCardUsesLeaves()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "FamilyTree.Web");
        var css = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "app.css")).Replace("\r\n", "\n");
        var app = File.ReadAllText(Path.Combine(root, "App", "App.razor"));

        css.Should().Contain("@keyframes ft-loading-grow").And.Contain("@keyframes ft-loading-sway");
        css.Should().Contain(".ft-loading-nodes path,\n    .ft-loading-text,");
        app.Should().Contain("ft-reconnect-leaves").And.NotContain("ft-reconnect-spinner");
        app.Should().NotContain("📡");
    }
}
