using System.Text.RegularExpressions;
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

    /// <summary>
    /// The text cut into runs, with those that name someone tagged in the story marked as them.
    /// Full names, maiden names, and a first name only one of them has.
    /// </summary>
    public static IEnumerable<(string Text, PersonDto? Person)> WithNames(string body, IEnumerable<PersonDto> tagged)
    {
        var names = tagged
            .SelectMany(p => new[] { p.FullName, $"{p.FirstName} {p.LastName}", $"{p.FirstName} {p.MaidenName}", p.FirstName }
                .Select(name => (Name: name.Trim(), Person: p)))
            .Where(x => x.Name.Length > 1)
            .GroupBy(x => x.Name)
            .Where(g => g.Select(x => x.Person.Id).Distinct().Count() == 1)
            .ToDictionary(g => g.Key, g => g.First().Person);
        if (names.Count == 0) return [(body, null)];

        // Longest first, so "Ann Lee" is one link and not "Ann" followed by " Lee".
        var pattern = $@"(?<![\p{{L}}\p{{N}}])({string.Join("|", names.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape))})(?![\p{{L}}\p{{N}}])";
        // Split keeps what the group captured, at the odd places.
        return Regex.Split(body, pattern)
            .Select((text, i) => (text, i % 2 == 1 ? names[text] : null))
            .Where(run => run.text.Length > 0);
    }

    public static string NotOnTheTree(StoryDto story) => story.UnlinkedPersonName ?? "someone not yet in the tree";
}
