using Bunit;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Modules.Pages;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Found 2026-12-19: the page lacked the components @using, so <CustomSection> went to the browser
// as an unknown element and its headings never showed. The build only warns (RZ10012).
[Trait("Category", "Regression")]
public class AboutLayoutsPageTests : ComponentTestBase
{
    [Fact]
    public void Sections_AreRenderedAsComponents()
    {
        var cut = RenderComponent<AboutLayouts>();

        cut.FindComponents<CustomSection>().Should().HaveCount(4);
        cut.FindAll("customsection").Should().BeEmpty();
    }
}
