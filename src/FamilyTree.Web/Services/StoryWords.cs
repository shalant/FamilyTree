using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.DTOs.Story;

namespace FamilyTree.Web.Services;

/// <summary>Who a story is about and who wrote it, worded the same on the list and on its page.</summary>
public static class StoryWords
{
    public static string By(StoryDto story) => story.AuthorDisplayName ?? story.AuthorName ?? "Unknown";

    /// <summary>Everyone in it who is on the tree, the person it is about first.</summary>
    public static IEnumerable<PersonDto> People(StoryDto story, IReadOnlyDictionary<Guid, PersonDto> people) =>
        story.AlsoAboutIds.Prepend(story.PersonId ?? Guid.Empty).Distinct()
            .Select(id => people.GetValueOrDefault(id)).OfType<PersonDto>();

    public static string About(StoryDto story, IReadOnlyDictionary<Guid, PersonDto> people) =>
        People(story, people).Select(p => p.FullName).ToList() is { Count: > 0 } names
            ? string.Join(", ", names)
            : NotOnTheTree(story);

    public static string NotOnTheTree(StoryDto story) => story.UnlinkedPersonName ?? "someone not yet in the tree";
}
