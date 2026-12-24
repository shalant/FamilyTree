namespace FamilyTree.Shared.Enums;

/// <summary>How exactly a stored date is known (2026-12-24). The date itself is always a whole
/// <see cref="DateOnly"/>: the 1st of the month, or 1 January, when that is all that's known.</summary>
public enum DatePrecision
{
    /// <summary>Saved before this was recorded. 1 January is read as "only the year", since that is
    /// how a year was typed in; anything else as the day itself. Never converted by the app.</summary>
    Unspecified = 0,
    Day = 1,
    Month = 2,
    Year = 3,
    AboutYear = 4,
}
