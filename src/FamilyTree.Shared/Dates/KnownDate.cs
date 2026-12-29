using System.Globalization;
using System.Text.RegularExpressions;
using FamilyTree.Shared.Enums;

namespace FamilyTree.Shared.Dates;

/// <summary>
/// A date and how exactly it is known: "4 Mar 1920", "Mar 1920", "1920" or "about 1920"
/// (2026-12-24). Everything that shows, compares or reads a date typed by a person goes through
/// here, so an invented day or month never reaches the screen. There is deliberately no implicit
/// conversion from <see cref="DateOnly"/>: a caller that forgets the precision must not compile.
/// </summary>
public readonly partial record struct KnownDate
{
    /// <summary>How far out "about" may be, either way.</summary>
    public const int AboutYears = 5;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public DateOnly Date { get; }

    /// <summary>As stored, so an untouched older date keeps <see cref="DatePrecision.Unspecified"/>.</summary>
    public DatePrecision Precision { get; }

    /// <summary>The unknown parts are set to the 1st, whatever was passed in.</summary>
    public KnownDate(DateOnly date, DatePrecision precision)
    {
        Precision = Enum.IsDefined(precision) ? precision : DatePrecision.Unspecified;
        Date = Precision switch
        {
            DatePrecision.Month => new DateOnly(date.Year, date.Month, 1),
            DatePrecision.Year or DatePrecision.AboutYear => new DateOnly(date.Year, 1, 1),
            _ => date,
        };
    }

    public static KnownDate? Of(DateOnly? date, DatePrecision precision) =>
        date is { } d ? new KnownDate(d, precision) : null;

    /// <summary>What <see cref="Precision"/> means: never Unspecified.</summary>
    public DatePrecision Kind => Precision != DatePrecision.Unspecified ? Precision
        : Date is { Month: 1, Day: 1 } ? DatePrecision.Year
        : DatePrecision.Day;

    public bool IsExact => Kind == DatePrecision.Day;
    public bool MonthIsKnown => Kind is DatePrecision.Day or DatePrecision.Month;
    public int Year => Date.Year;

    /// <summary>The first and last day it can mean. "About 1920" counts as 1920 here; see
    /// <see cref="EarliestPossible"/> for the leeway.</summary>
    public DateOnly Earliest => Date;
    public DateOnly Latest => Kind switch
    {
        DatePrecision.Day => Date,
        DatePrecision.Month => new DateOnly(Date.Year, Date.Month, DateTime.DaysInMonth(Date.Year, Date.Month)),
        _ => new DateOnly(Date.Year, 12, 31),
    };

    public DateOnly EarliestPossible => Kind == DatePrecision.AboutYear ? Earliest.AddYears(-Math.Min(AboutYears, Year - 1)) : Earliest;
    public DateOnly LatestPossible => Kind == DatePrecision.AboutYear ? Latest.AddYears(Math.Min(AboutYears, 9999 - Year)) : Latest;

    /// <summary>For reading: "4 Mar 1920", "Mar 1920", "1920", "about 1920".</summary>
    public override string ToString() => Kind switch
    {
        DatePrecision.Day => Date.ToString("d MMM yyyy", Inv),
        DatePrecision.Month => Date.ToString("MMM yyyy", Inv),
        DatePrecision.AboutYear => "about " + Date.ToString("yyyy", Inv),
        _ => Date.ToString("yyyy", Inv),
    };

    /// <summary>Within a sentence: "on 4 Mar 1920", "in Mar 1920", "in 1920", "about 1920".</summary>
    public string InSentence => Kind switch
    {
        DatePrecision.Day => $"on {this}",
        DatePrecision.AboutYear => ToString(),
        _ => $"in {this}",
    };

    /// <summary>For the entry box, in the words a person would type; <see cref="TryParse"/> reads it back.</summary>
    public string ToInput() => Kind switch
    {
        DatePrecision.Day => Date.ToString("MMMM d, yyyy", Inv),
        DatePrecision.Month => Date.ToString("MMMM yyyy", Inv),
        _ => ToString(),
    };

    /// <summary>For the CSV export: only the parts that are known, sortable.</summary>
    public string ToExport() => Kind switch
    {
        DatePrecision.Day => Date.ToString("yyyy-MM-dd", Inv),
        DatePrecision.Month => Date.ToString("yyyy-MM", Inv),
        _ => ToString(),
    };

    // ── reading what someone typed ─────────────────────────────────────────────

    public const string Hint = "Try 1920, about 1920, March 1920 or March 4, 1920.";

    /// <summary>Reads a typed date. Blank is valid and means none. Never guesses: anything it can't
    /// read exactly one way fails with a message to show beside the box.</summary>
    public static bool TryParse(string? typed, out KnownDate? date, out string error)
    {
        date = null;
        error = "";
        var s = Spaces().Replace((typed ?? "").Replace(',', ' '), " ").Trim().ToLowerInvariant();
        if (s.Length == 0) return true;

        var about = About().Match(s);
        if (about.Success)
        {
            s = s[about.Length..].Trim();
            if (!YearOnly().IsMatch(s))
                return Fail("\"About\" works with a year alone, such as about 1920.", out error);
            date = new KnownDate(new DateOnly(int.Parse(s, Inv), 1, 1), DatePrecision.AboutYear);
            return true;
        }

        if (YearOnly().IsMatch(s))
        {
            date = new KnownDate(new DateOnly(int.Parse(s, Inv), 1, 1), DatePrecision.Year);
            return true;
        }

        if (Decade().IsMatch(s))
            return Fail("For a decade, give the closest year you can, such as about 1925.", out error);

        int year, month, day;
        if (Iso().Match(s) is { Success: true } iso)
            (year, month, day) = (Num(iso, 1), Num(iso, 2), Num(iso, 3));
        else if (Slashes().Match(s) is { Success: true } sl)
        {
            (month, day, year) = (Num(sl, 1), Num(sl, 2), Num(sl, 3));
            if (month > 12 && day <= 12) (month, day) = (day, month); // 25/3/1920 can only be read one way
        }
        else if (MonthSlashYear().Match(s) is { Success: true } my)
            (year, month, day) = (Num(my, 2), Num(my, 1), 0);
        else if (NameYear().Match(s) is { Success: true } ny && MonthOf(ny.Groups[1].Value) is { } m1)
            (year, month, day) = (Num(ny, 2), m1, 0);
        else if (NameDayYear().Match(s) is { Success: true } ndy && MonthOf(ndy.Groups[1].Value) is { } m2)
            (year, month, day) = (Num(ndy, 3), m2, Num(ndy, 2));
        else if (DayNameYear().Match(s) is { Success: true } dny && MonthOf(dny.Groups[2].Value) is { } m3)
            (year, month, day) = (Num(dny, 3), m3, Num(dny, 1));
        else
            return Fail(ShortYear().IsMatch(s) ? "Write the year in full, such as 1920." : Hint, out error);

        if (month is < 1 or > 12) return Fail($"There is no month {month}. {Hint}", out error);
        if (day == 0 && s.Split(' ', '/', '-', '.').Length < 3)
        {
            date = new KnownDate(new DateOnly(year, month, 1), DatePrecision.Month);
            return true;
        }
        if (day < 1 || day > DateTime.DaysInMonth(year, month))
            return Fail($"There is no {new DateOnly(year, month, 1).ToString("MMMM", Inv)} {day} in {year}.", out error);
        date = new KnownDate(new DateOnly(year, month, day), DatePrecision.Day);
        return true;
    }

    private static bool Fail(string message, out string error) { error = message; return false; }

    private static int Num(Match m, int group) => int.Parse(m.Groups[group].Value, Inv);

    // "mar", "march", "sept": three letters or more of one month's name.
    private static int? MonthOf(string word)
    {
        if (word.Length < 3) return null;
        for (var m = 1; m <= 12; m++)
            if (Inv.DateTimeFormat.GetMonthName(m).StartsWith(word, StringComparison.OrdinalIgnoreCase)) return m;
        return null;
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"^(about|abt\.?|around|approximately|approx\.?|circa|ca\.?|c\.?|~)\s*(?=\S)(?![a-z])|^(about|around|circa)\s+")] private static partial Regex About();
    [GeneratedRegex(@"^[1-9][0-9]{3}$")] private static partial Regex YearOnly();
    [GeneratedRegex(@"^(the )?([1-9][0-9]{3}|[0-9]0)'?s$")] private static partial Regex Decade();
    [GeneratedRegex(@"^([1-9][0-9]{3})-([0-9]{1,2})-([0-9]{1,2})$")] private static partial Regex Iso();
    [GeneratedRegex(@"^([0-9]{1,2})[/.\-]([0-9]{1,2})[/.\-]([1-9][0-9]{3})$")] private static partial Regex Slashes();
    [GeneratedRegex(@"^([0-9]{1,2})[/.\-]([1-9][0-9]{3})$")] private static partial Regex MonthSlashYear();
    [GeneratedRegex(@"^([a-z]+)\.? ([1-9][0-9]{3})$")] private static partial Regex NameYear();
    [GeneratedRegex(@"^([a-z]+)\.? ([0-9]{1,2})(?:st|nd|rd|th)? ([1-9][0-9]{3})$")] private static partial Regex NameDayYear();
    [GeneratedRegex(@"^([0-9]{1,2})(?:st|nd|rd|th)? (?:of )?([a-z]+)\.? ([1-9][0-9]{3})$")] private static partial Regex DayNameYear();
    [GeneratedRegex(@"(^|[^0-9])'?[0-9]{2}$")] private static partial Regex ShortYear();
}
