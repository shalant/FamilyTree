using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>Whose birthday it is, or who died on this date, in words, for the line above the tree. Pure: the date is the
/// viewer's own (<see cref="ViewerTime"/>), passed in.</summary>
public static class OnThisDay
{
    public sealed record Line(Guid PersonId, string Text);

    /// <summary>Living people first. A date of 1 January is how a year-only date has been typed in
    /// (<see cref="PersonDto.FormatDate"/>), so it is never treated as a birthday here.</summary>
    public static List<Line> For(IEnumerable<PersonDto> people, DateOnly today)
    {
        var here = people.Where(p => p.DeletedAt is null).OrderBy(p => p.FullName).ToList();

        var born = here.Where(p => Falls(p.BirthDate, today))
            .OrderBy(p => p.IsDeceased)
            .Select(p => new Line(p.Id, Words(p, today.Year - p.BirthDate!.Value.Year)));

        var died = here.Where(p => Falls(p.DeathDate, today) && p.DeathDate!.Value.Year < today.Year)
            .Select(p => (p, years: today.Year - p.DeathDate!.Value.Year))
            .Select(x => new Line(x.p.Id, $"Remembering {x.p.FullName}, who died {x.years} {Years(x.years)} ago today."));

        return [.. born, .. died];
    }

    private static bool Falls(DateOnly? date, DateOnly today) =>
        date is { } d && d is not { Month: 1, Day: 1 } && d <= today && Birthday.IsToday(d, today);

    private static string Years(int n) => n == 1 ? "year" : "years";

    private static string Words(PersonDto p, int years) =>
        years == 0 ? $"{p.FullName} was born today."
        : p.IsDeceased ? $"{p.FullName} was born {years} {Years(years)} ago today."
        : $"{p.FullName} turns {years} today.";
}
