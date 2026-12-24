using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>One person's life in order, for the "Life" list in their panel: birth, marriages and
/// death from where they are already stored, with life events in between. Pure.</summary>
public static class LifeStory
{
    /// <param name="Event">The event behind the line, or null for a birth, marriage or death, which
    /// are changed on the person form.</param>
    public sealed record Entry(string Dates, string Title, string? Place, string? Notes, string? With, LifeEventDto? Event);

    public static List<Entry> For(PersonDto person, IEnumerable<LifeEventDto> events, IReadOnlyCollection<PersonDto> people)
    {
        var names = people.DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => p.FullName);
        // Rank only settles ties, so "1950" for both a birth and a move still reads birth first.
        var lines = new List<(DateOnly? At, int Rank, Entry Entry)>();

        if (person.Born is { } born)
            lines.Add((born.Earliest, 0, new($"{born}", "Born", person.BirthPlace, null, null, null)));
        foreach (var m in person.Marriages)
            if (m.Married is { } on && names.TryGetValue(m.SpouseId, out var spouse))
                lines.Add((on.Earliest, 1, new($"{on}", $"Married {spouse}", null, null, null, null)));
        foreach (var e in events)
        {
            var with = string.Join(", ", e.PersonIds.Where(id => id != person.Id)
                .Select(id => names.GetValueOrDefault(id)).Where(n => n is not null));
            lines.Add(((e.When ?? e.Until)?.Earliest, 1,
                new(Dates(e), LifeEventWords.Title(e.Type, e.Title, person.Gender), e.Place, e.Notes, with.Length > 0 ? with : null, e)));
        }
        // By the last day it can mean, so a year alone doesn't put a death before that year's events.
        if (person.Died is { } died)
            lines.Add((died.Latest, 2, new($"{died}", "Died", person.DeathPlace, null, null, null)));

        return [.. lines.OrderBy(l => l.At ?? DateOnly.MaxValue).ThenBy(l => l.Rank).Select(l => l.Entry)];
    }

    private static string Dates(LifeEventDto e) => (e.When, e.Until) switch
    {
        ({ } from, { } to) => $"{from} – {to}",
        ({ } from, null) => $"{from}",
        (null, { } to) => $"until {to}",
        _ => "",
    };
}
