using FamilyTree.Shared.Dates;
using FamilyTree.Shared.Enums;

namespace FamilyTree.Core.Services;

/// <summary>A person's name, dates and gender: all the plausibility rules look at.</summary>
public sealed record LifeDates(string Name, KnownDate? BirthDate, KnownDate? DeathDate, Gender? Gender);

public enum PlausibilitySeverity
{
    /// <summary>Impossible: the server refuses the save.</summary>
    Error,
    /// <summary>Unlikely but possible: the form asks "are you sure?" and the server allows it.</summary>
    Warning,
}

public sealed record PlausibilityFinding(PlausibilitySeverity Severity, string Message);

/// <summary>
/// Entry guardrails (Outreach readiness A3, 2026-10-25). One set of rules for dates that
/// can't be right and dates that are probably a slip, so the server's refusals and the
/// form's warnings never disagree. <see cref="PersonService"/> and
/// <see cref="RelationshipService"/> refuse <see cref="PlausibilitySeverity.Error"/>s;
/// <c>PersonForm</c> shows <see cref="PlausibilitySeverity.Warning"/>s and saves only once
/// the user confirms. Before this, the parent-age and posthumous-birth limits were hard
/// errors duplicated in both services, with nothing between "fine" and "refused".
///
/// Only biological parent links are checked: an adoptive parent can be any age, and could
/// adopt after a death in the family.
///
/// A date may be known only to the month or year (2026-12-24). A finding is raised only if no
/// day it could mean would be fine, so "1920" is never treated as 1 January. "About" counts as
/// that year, except after a mother's death, where <see cref="KnownDate.AboutYears"/> either
/// way are allowed: a parent "about" the child's age is still wrong, and would be drawn below
/// their own child.
/// </summary>
public static class PlausibilityRules
{
    public const int MinParentAge = 12;
    public const int MaxMotherAge = 55;
    public const int MaxParentAge = 80;
    public const int MaxLifespan = 110;
    public const int MinMarriageAge = 12;
    public const int MaxSiblingGap = 50;
    public static readonly DateOnly EarliestBirth = new(1800, 1, 1);

    /// <summary>
    /// A person's own dates, refused by <see cref="PersonService"/> on every save. Moved here
    /// from PersonService (B8, 2026-10-27) so the Data check can find rows that slipped past
    /// it (an older import path, a direct database edit).
    /// </summary>
    public static IEnumerable<PlausibilityFinding> CheckRecordedDates(KnownDate? birth, KnownDate? death, DateOnly today)
    {
        if (birth?.Earliest > today) yield return Error("Birth date cannot be in the future.");
        if (birth?.Latest < EarliestBirth) yield return Error("Birth date cannot be before 1800.");
        if (death?.Earliest > today) yield return Error("Death date cannot be in the future.");
        // The same day is allowed: a baby can die on the day they are born.
        if (birth?.Earliest > death?.Latest)
            yield return Error("Birth date can't be after the death date.");
    }

    public static IEnumerable<PlausibilityFinding> CheckPerson(LifeDates person, DateOnly today)
    {
        if (person.BirthDate is not { } born) yield break;

        if (person.DeathDate is { } died)
        {
            if (YoungestOn(born, died) > MaxLifespan)
                yield return Warn($"{person.Name} would have been {AgeText(born, died)} when they died.");
        }
        else
        {
            var now = new KnownDate(today, DatePrecision.Day);
            if (YoungestOn(born, now) > MaxLifespan)
                yield return Warn($"{person.Name} would be {AgeText(born, now)} today. If they have died, add a death date.");
        }
    }

    public static IEnumerable<PlausibilityFinding> CheckParentChild(LifeDates parent, LifeDates child)
    {
        if (child.BirthDate is not { } childBorn) yield break;

        if (parent.BirthDate is { } parentBorn)
        {
            if (parentBorn.Earliest >= childBorn.Latest)
            {
                yield return Error($"{parent.Name} was born {parentBorn.InSentence}, not before {child.Name} " +
                                   $"({childBorn}), so can't be {child.Name}'s parent.");
                yield break;
            }

            var age = AgeText(parentBorn, childBorn);
            var youngest = YoungestOn(parentBorn, childBorn);
            if (OldestOn(parentBorn, childBorn) < MinParentAge)
                yield return Warn($"{parent.Name} would have been {age} when {child.Name} was born.");
            else if (youngest > MaxParentAge)
                yield return Warn($"{parent.Name} would have been {age} when {child.Name} was born.");
            else if (parent.Gender == Gender.Female && youngest > MaxMotherAge)
                yield return Warn($"{parent.Name} would have been {age} when she gave birth to {child.Name}.");
        }

        if (parent.DeathDate is { } parentDied && childBorn.Earliest > parentDied.Latest)
        {
            // A mother can't give birth after her death. A father can die before the birth,
            // but not much more than nine months before; a year leaves room for a date
            // that's only roughly right. Gender unknown: could be either, so no finding
            // inside the year.
            if (parent.Gender == Gender.Female && childBorn.EarliestPossible > parentDied.LatestPossible)
                yield return Error($"{parent.Name} died {parentDied.InSentence}, before {child.Name} was born " +
                                   $"({childBorn}), so can't be {child.Name}'s mother.");
            else if (parent.Gender == Gender.Female)
                yield return Warn($"{parent.Name} died {parentDied.InSentence}, before {child.Name} was born ({childBorn}).");
            else if (childBorn.Earliest > parentDied.Latest.AddYears(1))
                yield return Warn($"{parent.Name} died {parentDied.InSentence}, more than a year before " +
                                  $"{child.Name} was born ({childBorn}).");
        }
    }

    /// <summary>
    /// An ancestor two or more generations up must be born before the descendant. Found by
    /// the write-path fuzz harness (B7, 2026-10-25): with the person in between dateless,
    /// <see cref="CheckParentChild"/> has nothing to compare on either link, so a grandparent
    /// born in 1980 of a grandchild born in 1891 was saved, and the tree drew the dateless
    /// parent above their own parent.
    /// </summary>
    public static PlausibilityFinding? CheckAncestor(LifeDates ancestor, LifeDates descendant, int generations)
    {
        if (ancestor.BirthDate is not { } a || descendant.BirthDate is not { } d || a.Earliest < d.Latest) return null;
        var kin = generations switch { 2 => "grandparent", 3 => "great-grandparent", _ => "ancestor" };
        return Error($"{ancestor.Name} was born {a.InSentence}, not before {descendant.Name} ({d}), " +
                     $"so can't be {descendant.Name}'s {kin}. Check the parents and children in between.");
    }

    /// <summary>
    /// An ancestor two or more generations up with nobody dated in between must be at least
    /// <see cref="MinParentAge"/> years older per generation. Allowed (B7, 2026-10-25) but
    /// drawn badly, because no row fits the undated people in between. Warnings only.
    /// </summary>
    public static PlausibilityFinding? CheckAncestorGap(LifeDates ancestor, LifeDates descendant, int generations)
    {
        if (ancestor.BirthDate is not { } a || descendant.BirthDate is not { } d || a.Earliest >= d.Latest) return null;
        if (OldestOn(a, d) >= MinParentAge * generations) return null;
        var kin = generations switch { 2 => "grandparent", 3 => "great-grandparent", _ => "ancestor" };
        return Warn($"{ancestor.Name} would have been {AgeText(a, d)} when {descendant.Name} was born, but is recorded as " +
                    $"{descendant.Name}'s {kin}. Check the parents and children in between.");
    }

    /// <summary>
    /// A marriage's dates against its partners' lives (B8, 2026-10-27), for the Data check.
    /// </summary>
    public static IEnumerable<PlausibilityFinding> CheckMarriage(
        LifeDates a, LifeDates b, KnownDate? start, KnownDate? end)
    {
        // Someone married to a partner who died before they were born (B7).
        foreach (var (p, q) in new[] { (a, b), (b, a) })
            if (p.DeathDate is { } died && q.BirthDate is { } born && died.Latest < born.Earliest)
                yield return Warn($"{p.Name} died {died.InSentence}, before {q.Name} was born ({born}), " +
                                  $"but they're recorded as married.");

        if (start is { } s && end is { } e && e.Latest < s.Earliest)
            yield return Warn($"The marriage of {a.Name} and {b.Name} ends ({e}) before it starts ({s}).");

        foreach (var f in CheckWedding([a, b], start, null)) yield return f;

        foreach (var p in new[] { a, b })
            if (end is { } en && p.DeathDate is { } died2 && en.Earliest > died2.Latest)
                yield return Warn($"The marriage of {a.Name} and {b.Name} ends ({en}) after " +
                                  $"{p.Name} died ({died2}).");
    }

    /// <summary>When a couple married, against each partner's life. Refused when it is set
    /// (RelationshipService.SetMarriageDateAsync) and by the form; since a later change to a birth or
    /// death date isn't checked against it on the server, the Data check looks again.</summary>
    public static IEnumerable<PlausibilityFinding> CheckWedding(
        IEnumerable<LifeDates> partners, KnownDate? married, DateOnly? today)
    {
        if (married is not { } on) yield break;
        if (on.Earliest > today) yield return Error("A wedding date cannot be in the future.");

        foreach (var p in partners)
        {
            if (p.BirthDate is { } born)
            {
                if (on.Latest < born.Earliest)
                    yield return Error($"The wedding ({on}) is before {p.Name} was born ({born}).");
                else if (OldestOn(born, on) < MinMarriageAge)
                    yield return Warn($"{p.Name} would have been {AgeText(born, on)} when they married.");
            }
            if (p.DeathDate is { } died && on.Earliest > died.Latest)
                yield return Error($"The wedding ({on}) is after {p.Name} died ({died}).");
        }
    }

    /// <summary>A life event against the lives of the people in it. After a death is only unlikely (a
    /// posthumous medal, a reburial); before a birth can't be.</summary>
    public static IEnumerable<PlausibilityFinding> CheckLifeEvent(
        IEnumerable<LifeDates> people, KnownDate? when, KnownDate? until, DateOnly today)
    {
        if (when?.Earliest > today || until?.Earliest > today) yield return Error("An event cannot be in the future.");
        if (when is { } from && until is { } to && to.LatestPossible < from.EarliestPossible)
            yield return Error($"It ends ({to}) before it starts ({from}).");
        if ((when ?? until) is not { } on) yield break;

        foreach (var p in people)
        {
            if (p.BirthDate is { } born && on.LatestPossible < born.EarliestPossible)
                yield return Error($"This ({on}) is before {p.Name} was born ({born}).");
            if (p.DeathDate is { } died && (until ?? on).EarliestPossible > died.LatestPossible)
                yield return Warn($"This ({until ?? on}) is after {p.Name} died ({died}).");
        }
    }

    /// <summary>Recorded siblings born generations apart (B7: a sibling born 1896 of someone
    /// whose own child was born 2005). Allowed but drawn badly.</summary>
    public static PlausibilityFinding? CheckSiblings(LifeDates a, LifeDates b)
    {
        if (a.BirthDate is not { } x || b.BirthDate is not { } y) return null;
        var (older, younger, ob, yb) = x.Date <= y.Date ? (a, b, x, y) : (b, a, y, x);
        return YoungestOn(ob, yb) > MaxSiblingGap
            ? Warn($"{older.Name} and {younger.Name} are recorded as siblings but were born {AgeText(ob, yb)} years apart.")
            : null;
    }

    /// <summary>Whole years from <paramref name="birth"/> to <paramref name="on"/>.</summary>
    public static int AgeOn(DateOnly birth, DateOnly on)
    {
        var age = on.Year - birth.Year;
        if (on < birth.AddYears(age)) age--;
        return age;
    }

    // The least and most someone's age could have been, given what is known of both dates.
    private static int YoungestOn(KnownDate birth, KnownDate on) => AgeOn(birth.Latest, on.Earliest);
    private static int OldestOn(KnownDate birth, KnownDate on) => AgeOn(birth.Earliest, on.Latest);

    private static string AgeText(KnownDate birth, KnownDate on) =>
        (birth.IsExact && on.IsExact ? "" : "about ") + AgeOn(birth.Date, on.Date);

    private static PlausibilityFinding Error(string message) => new(PlausibilitySeverity.Error, message);
    private static PlausibilityFinding Warn(string message) => new(PlausibilitySeverity.Warning, message);
}
