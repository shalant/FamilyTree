using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Lighthouse 2026-12-04: "Buttons do not have an accessible name". An icon alone says nothing to a
// screen reader, so every MudIconButton carries an aria-label.
public class IconButtonNameTests
{
    [Fact]
    public void EveryMudIconButtonHasAnAriaLabel()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FamilyTree.sln"))) dir = dir.Parent;

        var tags = Directory
            .GetFiles(Path.Combine(dir!.FullName, "src", "FamilyTree.Web"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Regex
                .Matches(File.ReadAllText(f), """<MudIconButton\b(?:"[^"]*"|'[^']*'|[^>"'])*>""")
                .Select(m => (File: Path.GetFileName(f), Tag: m.Value)))
            .ToList();

        tags.Should().NotBeEmpty();
        tags.Where(t => !t.Tag.Contains("aria-label=")).Should().BeEmpty();
    }
}
