using Bunit;
using FamilyTree.Web.Modules.Pages;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class FaqLeafTests : ComponentTestBase
{
    // 2026-12-21 (UX/UI review L2): five leaf colours could read as a code; the FAQ says they don't mean anything.
    [Fact]
    public void TheFaq_SaysLeafColoursMeanNothing_AndPointsToSettings()
    {
        var cut = RenderComponent<Faq>();

        cut.Markup.Should().Contain("Why are some people leaves, in different colours?");
        cut.Markup.Should().Contain("doesn't mean anything").And.Contain("Settings");
    }
}
