using Bunit;
using FamilyTree.Web.Modules.Pages;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// /privacy is the policy given to Google for sign-in (2026-12-12). The contact address is
// configuration, so it never sits in the public repo and the page still reads without one.
public class PrivacyPageTests : ComponentTestBase
{
    private IRenderedComponent<Privacy> Render(string? contact)
    {
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Privacy:ContactEmail"] = contact })
            .Build());
        return RenderComponent<Privacy>();
    }

    [Fact]
    public void ConfiguredContactAddress_IsShownAsAMailLink()
    {
        var cut = Render("privacy@example.com");

        cut.Find("a[href='mailto:privacy@example.com']").TextContent.Should().Be("privacy@example.com");
    }

    [Fact]
    public void WithoutAContactAddress_SaysHowToReachSomeone_WithNoEmptyMailLink()
    {
        var cut = Render(null);

        cut.Markup.Should().Contain("Ask the family member who invited you");
        cut.FindAll("a[href^='mailto:']").Should().BeEmpty();
    }

    // Addresses are kept and sent to an outside service, so the policy has to say both.
    [Fact]
    public void SaysAddressesAreKept_AndWhoIsAskedWhereTheyAre()
    {
        var text = Render(null).Find(".ft-privacy").TextContent;

        text.Should().Contain("latest internet address").And.Contain("90 days").And.Contain("ipwho.is");
    }
}
