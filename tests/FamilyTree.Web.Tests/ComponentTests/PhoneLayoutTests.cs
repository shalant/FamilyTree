using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// The phone styles (app.css) and the scripts (window.ftIsPhone) must agree on what a phone is, or the
// page is half one layout and half the other.
public class PhoneLayoutTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "FamilyTree.Web", "wwwroot", .. parts]));

    [Fact]
    public void CssAndScripts_AskTheSameQuestion()
    {
        var phone = Regex.Match(Read("js", "ftUtils.js"), @"ftIsPhone = \(\) => window\.matchMedia\(\s*'([^']+)'").Groups[1].Value;
        phone.Should().Contain("max-width: 768px");

        var css = Read("css", "app.css");
        css.Should().Contain($"@media {phone} {{");
        css.Should().NotContain("@media (max-width: 768px) {", "that leaves out a phone held sideways");
    }
}
