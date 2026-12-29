using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;

namespace FamilyTree.Web.Services;

/// <summary>Whose birthday, wedding, graduation or bar or bat mitzvah falls on this date, or who died on
/// it, in words, for the line above the tree. Pure: the date is the viewer's own (<see cref="ViewerTime"/>), passed in.</summary>
public static class OnThisDay
{
    public sealed record Line(Guid PersonId, string Text);

    /// <summary>Living people first. A date not known to the day never falls on today
    /// (<see cref="Birthday"/>).</summary>
    public static List<Line> For(IEnumerable<PersonDto> people, DateOnly today, IEnumerable<LifeEventDto>? events = null)
    {
        var here = people.Where(p => p.DeletedAt is null).OrderBy(p => p.FullName).ToList();

        var born = here.Where(p => Falls(p.Born, today))
            .OrderBy(p => p.IsDeceased)
            .Select(p => new Line(p.Id, Words(p, today.Year - p.BirthDate!.Value.Year)));

        var died = here.Where(p => Falls(p.Died, today) && p.DeathDate!.Value.Year < today.Year)
            .Select(p => (p, years: today.Year - p.DeathDate!.Value.Year))
            .Select(x => new Line(x.p.Id, $"Remembering {x.p.FullName}, who died {x.years} {Years(x.years)} ago today."));

        // Current marriages with both partners living, each once.
        var byId = here.ToDictionary(p => p.Id);
        var wed = here.Where(p => !p.IsDeceased)
            .SelectMany(p => p.Marriages.Where(m => !m.Ended && p.Id.CompareTo(m.SpouseId) < 0 && Falls(m.Married, today))
                .Select(m => (p, spouse: byId.GetValueOrDefault(m.SpouseId), years: today.Year - m.Married!.Value.Year)))
            .Where(x => x.spouse is { IsDeceased: false })
            .Select(x => new Line(x.p.Id, x.years == 0
                ? $"{x.p.FullName} and {x.spouse!.FullName} were married today."
                : $"{x.p.FullName} and {x.spouse!.FullName} were married {x.years} {Years(x.years)} ago today."));

        // Only the happy kinds: a war or an unknown "something else" must never come up unasked.
        var marked = (events ?? [])
            .Where(e => e.Type is LifeEventType.Graduation or LifeEventType.BarBatMitzvah && Falls(e.When, today))
            .SelectMany(e => e.PersonIds.Select(byId.GetValueOrDefault).Where(p => p is { IsDeceased: false })
                .Select(p => new Line(p!.Id, Words(e.Type, p, today.Year - e.When!.Value.Year))));

        return [.. born, .. wed, .. marked, .. died];
    }

    private static bool Falls(KnownDate? date, DateOnly today) =>
        date is { } d && d.Date <= today && Birthday.IsToday(d, today);

    private static string Years(int n) => n == 1 ? "year" : "years";

    private static string Words(LifeEventType type, PersonDto p, int years)
    {
        var ago = years == 0 ? "today" : $"{years} {Years(years)} ago today";
        return type == LifeEventType.Graduation
            ? $"{p.FullName} graduated {ago}."
            : $"{p.FullName}'s {LifeEventWords.Mitzvah(p.Gender).ToLowerInvariant()} {(years == 0 ? "is" : "was")} {ago}.";
    }

    private static string Words(PersonDto p, int years) =>
        years == 0 ? $"{p.FullName} was born today."
        : p.IsDeceased ? $"{p.FullName} was born {years} {Years(years)} ago today."
        : $"{p.FullName} turns {years} today.";
}
