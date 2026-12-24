namespace FamilyTree.Web.Services;

/// <summary>Whether today is someone's birthday, for the small bird that sits on their leaf.
/// Pure, so the date comes in from the caller: the server runs on UTC, so "today" is the viewer's
/// own date (<see cref="ViewerTime"/>), not the server's.</summary>
public static class Birthday
{
    /// <summary>True on the anniversary of <paramref name="born"/>. A 29 February birthday is kept
    /// on 28 February in years that have no 29th. No birth date, or a default (unset) <paramref name="today"/>,
    /// is never a birthday, nor is 1 January, which is how a year-only date has been typed in
    /// (<see cref="FamilyTree.Shared.DTOs.Person.PersonDto.FormatDate"/>).</summary>
    public static bool IsToday(DateOnly? born, DateOnly today)
    {
        if (born is not { } b || today == default) return false;
        if (b is { Month: 1, Day: 1 }) return false;
        if (b.Month == 2 && b.Day == 29 && !DateTime.IsLeapYear(today.Year))
            return today.Month == 2 && today.Day == 28;
        return b.Month == today.Month && b.Day == today.Day;
    }
}
