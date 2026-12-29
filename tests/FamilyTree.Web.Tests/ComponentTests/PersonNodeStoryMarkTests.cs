using Bunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class PersonNodeStoryMarkTests : ComponentTestBase
{
    private static readonly PersonDto Vera = new() { Id = Guid.NewGuid(), FirstName = "Vera", LastName = "Hallam" };

    private IRenderedComponent<PersonNode> Node(bool hasStory, Action<PersonDto>? onStory = null, Action<PersonDto>? onClick = null) =>
        RenderComponent<PersonNode>(p => p
            .Add(x => x.Person, Vera)
            .Add(x => x.Left, 0).Add(x => x.Top, 0).Add(x => x.Size, 60)
            .Add(x => x.RelativeDepth, 1).Add(x => x.IsFocus, false)
            .Add(x => x.HasStory, hasStory)
            .Add(x => x.OnStoryClick, v => onStory?.Invoke(v))
            .Add(x => x.OnClick, v => onClick?.Invoke(v)));

    [Fact]
    public void NoMark_WithoutAStory() =>
        Node(false).FindAll(".person-story-mark").Should().BeEmpty();

    [Fact]
    public async Task Mark_OpensTheStories_NotJustThePerson()
    {
        PersonDto? story = null, clicked = null;
        var mark = Node(true, v => story = v, v => clicked = v).Find(".person-story-mark");

        mark.GetAttribute("aria-label").Should().Be("Read a story about Vera");
        await ClickAsync(mark);

        story.Should().Be(Vera);
        clicked.Should().BeNull();
    }
}
