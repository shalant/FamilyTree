using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>Whose birthday or wedding anniversary it is, or who died on this date, in words, for the line above the tree. Pure: the date is the
/// viewer's own (<see cref="ViewerTime"/>), passed in.</summary>
public static class OnThisDay
{
    public sealed record Line(Guid PersonId, string Text);

    /// <summary>Living people first. A date not known to the day never falls on today
    /// (<see cref="Birthday"/>).</summary>
    public static List<Line> For(IEnumerable<PersonDto> people, DateOnly today)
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

        return [.. born, .. wed, .. died];
    }

    private static bool Falls(KnownDate? date, DateOnly today) =>
        date is { } d && d.Date <= today && Birthday.IsToday(d, today);

    private static string Years(int n) => n == 1 ? "year" : "years";

    private static string Words(PersonDto p, int years) =>
        years == 0 ? $"{p.FullName} was born today."
        : p.IsDeceased ? $"{p.FullName} was born {years} {Years(years)} ago today."
        : $"{p.FullName} turns {years} today.";
}
