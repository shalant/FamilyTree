using System.Text.RegularExpressions;
using Bunit;
using FluentAssertions;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Asked for 2026-12-25: every box is a complete rectangle with its title above it and an example inside.
// MudBlazor's own Label sits in a gap cut in the border, so it isn't used on boxes at all; the title is
// an ft-field-label above, repeated as an aria-label because the two aren't otherwise connected.
public class FieldTitleTests : ComponentTestBase
{
    [Fact]
    public void NoBoxUsesMudBlazorsOwnLabel() =>
        Offenders(t => Regex.IsMatch(Bare(t), @"\sLabel=")).Should().BeEmpty("the title goes above the box, as an ft-field-label");

    [Fact]
    public void EveryBoxIsAFullRectangle() =>
        Offenders(t => !t.Contains("Variant=\"Variant.Outlined\"")).Should().BeEmpty();

    [Fact]
    public void EveryBoxHasAnAccessibleName() =>
        // StoryRespond's come from Draft(), with the rest of the attributes it sets on the box.
        Offenders(t => !Regex.IsMatch(Bare(t), @"\saria-label=") && !t.Contains("UserAttributes='Draft(")).Should().BeEmpty();

    // A dropdown that always has something chosen would never show one.
    [Fact]
    public void EveryBoxToTypeInHasAPlaceholder() =>
        Offenders(t => !t.StartsWith("<MudSelect") && !t.Contains("ReadOnly=\"true\"") && !Regex.IsMatch(Bare(t), @"\sPlaceholder="))
            .Should().BeEmpty();

    // The rules above are only worth having if the name reaches the element a screen reader lands on.
    [Fact]
    public void TheAccessibleName_ReachesTheBoxItself()
    {
        RenderComponent<MudPopoverProvider>();
        RenderComponent<MudTextField<string>>(p => p.AddUnmatched("aria-label", "Named")).FindAll("input[aria-label='Named']").Should().NotBeEmpty();
        RenderComponent<MudSelect<string>>(p => p.AddUnmatched("aria-label", "Named")).FindAll("input[aria-label='Named']").Should().NotBeEmpty();
        RenderComponent<MudDatePicker>(p => p.AddUnmatched("aria-label", "Named")).FindAll("input[aria-label='Named']").Should().NotBeEmpty();
    }

    // Without quoted values, so an expression can't be mistaken for an attribute.
    private static string Bare(string tag) => Regex.Replace(tag, "\"[^\"]*\"", "\"\"");

    private static List<string> Offenders(Func<string, bool> wrong)
    {
        var all = Boxes().ToList();
        all.Should().HaveCountGreaterThan(50, "the scan has to be finding them");
        return all.Where(b => wrong(b.Tag)).Select(b => $"{b.File}:{b.Line}").ToList();
    }

    private static IEnumerable<(string File, int Line, string Tag)> Boxes()
    {
        var web = Path.Combine(RepoRoot(), "src", "FamilyTree.Web");
        foreach (var file in Directory.GetFiles(web, "*.razor", SearchOption.AllDirectories)
                     .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]")))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"<(MudTextField|MudSelect|MudAutocomplete|MudDatePicker|MudNumericField)(?=\s)"))
            {
                // The tag ends at the first '>' outside a quoted value: OnClick="@(() => …)" has one.
                var end = m.Index;
                for (var inQuote = false; end < text.Length && (inQuote || text[end] != '>'); end++)
                    if (text[end] == '"') inQuote = !inQuote;
                var tag = text[m.Index..end];
                // The calendar inside KnownDateField is not a box.
                if (tag.Contains("PickerVariant.Static")) continue;
                yield return (Path.GetFileName(file), text[..m.Index].Count(c => c == '\n') + 1, tag);
            }
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FamilyTree.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found");
    }
}
