using Xunit;
using System.Text.RegularExpressions;

namespace FamilyTree.Web.Tests;

public class BrandFontTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "FamilyTree.Web")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine([dir!.FullName, "src", "FamilyTree.Web", .. parts]));
    }

    // The stylesheet asked for Lora and Inter for months while the page only loaded Roboto,
    // so visitors saw Georgia and the system font.
    [Theory]
    [Trait("Category", "Regression")]
    [InlineData("--ft-font-display")]
    [InlineData("--ft-font-body")]
    public void FontNamedByToken_IsLoadedByThePage(string token)
    {
        var font = Regex.Match(Read("wwwroot", "css", "app.css"), token + @":\s*'([^']+)'").Groups[1].Value;

        Assert.NotEmpty(font);
        Assert.Contains("family=" + font.Replace(' ', '+') + ":", Read("App", "App.razor"));
    }
}
