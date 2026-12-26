using Bunit;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class MakerCreditTests : ComponentTestBase
{
    [Fact]
    public void ThePageFooter_SaysWhoMadeTheApp()
    {
        var link = RenderComponent<PageFooter>().Find("a.ft-maker");

        link.TextContent.Should().Be("Made by Doug Rosenberg");
        link.GetAttribute("href").Should().Be("/about#made-by");
    }
}
