using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Life events in the GEDCOM export (2026-12-24).
public class GedcomLifeEventTests
{
    private readonly TestDbContextFactory _db = new();
    private readonly Guid _family = Guid.NewGuid();
    private int _order;

    private Person P(string first, Gender? gender, string? notes = null) => new()
    {
        Id = Guid.NewGuid(), FirstName = first, LastName = "Small", FamilyId = _family, Gender = gender, BiographyNotes = notes, CreatedAt = DateTime.UtcNow,
    };

    private LifeEvent E(LifeEventType type, string? title, params Person[] people) => new()
    {
        Id = Guid.NewGuid(), FamilyId = _family, Type = type, Title = title, CreatedAt = DateTime.UtcNow.AddSeconds(_order++),
        People = [.. people.Select(p => new LifeEventPerson { PersonId = p.Id })],
    };

    // The lines of one person's record, without the name and sex lines every record has.
    private async Task<List<string>> ExportAsync(string first, IEnumerable<Person> people, params LifeEvent[] events)
    {
        await using (var ctx = _db.CreateDbContext())
        {
            ctx.Families.Add(new Family { Id = _family, Name = "Small", CreatedAt = DateTime.UtcNow });
            ctx.People.AddRange(people);
            ctx.LifeEvents.AddRange(events);
            await ctx.SaveChangesAsync();
        }
        var ged = await new GedcomExportService(_db, new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = _family }).ExportAsync();
        return [.. ged.ReplaceLineEndings("\n").Split('\n')
            .SkipWhile(l => l != $"1 NAME {first} /Small/").TakeWhile(l => !l.StartsWith("0 "))
            .SkipWhile(l => !l.StartsWith("1 SEX")).Skip(1)];
    }

    [Fact]
    public async Task EachKind_IsWrittenAsWhatWasRecorded()
    {
        var ann = P("Ann", Gender.Female);
        var move = E(LifeEventType.Move, "Came to America", ann);
        (move.Date, move.DatePrecision, move.Place) = (new(1938, 6, 1), DatePrecision.Month, "New York");
        var school = E(LifeEventType.Graduation, "City College", ann);
        (school.Date, school.DatePrecision) = (new(1942, 6, 9), DatePrecision.Day);

        (await ExportAsync("Ann", [ann],
            E(LifeEventType.BarBatMitzvah, null, ann), E(LifeEventType.MilitaryService, null, ann), E(LifeEventType.Other, "Won the prize", ann),
            move, school)).Should().Equal(
            "1 BASM",
            "1 EVEN", "2 TYPE Military service",
            "1 EVEN", "2 TYPE Won the prize",
            "1 EVEN Came to America", "2 TYPE Moved", "2 DATE JUN 1938", "2 PLAC New York",
            "1 GRAD", "2 TYPE City College", "2 DATE 09 JUN 1942");
    }

    [Fact]
    public async Task ASharedEvent_IsOnBothPeople_AndNamesTheOther_ButNotSomeoneDeleted()
    {
        var (ann, bob, gone) = (P("Ann", Gender.Female), P("Bob", Gender.Male), P("Gone", null));
        gone.DeletedAt = DateTime.UtcNow;
        var move = E(LifeEventType.Move, null, ann, bob, gone);
        move.Notes = "By ship.\nThird class.";

        (await ExportAsync("Bob", [ann, bob, gone], move)).Should().Equal(
            "1 EVEN", "2 TYPE Moved", "2 NOTE By ship.", "3 CONT Third class.", "3 CONT With Ann Small.");
    }

    [Fact]
    public async Task APeriod_UsesFromAndTo_AndSaysAboutInTheNote()
    {
        var bob = P("Bob", Gender.Male);
        var navy = E(LifeEventType.MilitaryService, "Navy", bob);
        (navy.Date, navy.DatePrecision, navy.EndDate, navy.EndDatePrecision) =
            (new(1941, 1, 1), DatePrecision.AboutYear, new(1945, 8, 1), DatePrecision.Month);
        var shop = E(LifeEventType.Work, "Bakery", bob);
        (shop.EndDate, shop.EndDatePrecision) = (new(1960, 1, 1), DatePrecision.Year);

        (await ExportAsync("Bob", [bob], navy, shop)).Should().Equal(
            "1 EVEN Navy", "2 TYPE Military service", "2 DATE FROM 1941 TO AUG 1945", "2 NOTE Dates as recorded: about 1941 to Aug 1945.",
            "1 EVEN Bakery", "2 TYPE Work", "2 DATE TO 1960");
    }

    [Fact]
    public async Task TypedLineBreaks_CannotStartARecord_AndADeletedEventIsLeftOut()
    {
        var ann = P("Ann", null);
        var bad = E(LifeEventType.Other, "Prize\n0 @X@ INDI", ann);
        bad.Place = "Here\r\n1 NAME Fake";
        var deleted = E(LifeEventType.Graduation, null, ann);
        deleted.DeletedAt = DateTime.UtcNow;

        (await ExportAsync("Ann", [ann], bad, deleted)).Should().Equal(
            "1 EVEN", "2 TYPE Prize 0 @X@ INDI", "2 PLAC Here 1 NAME Fake");
    }

    [Fact, Trait("Category", "Regression")]
    public async Task ALongNote_ReadsBackExactly_WithoutAddedLineBreaks()
    {
        var note = string.Join(" ", Enumerable.Range(1, 150).Select(i => $"word{i}")) + "🎂\nA second line.";
        var ann = P("Ann", null, note);

        var lines = await ExportAsync("Ann", [ann]);

        lines.Should().OnlyContain(l => l.Length < 255);
        // As a reader puts it back together, trimming what it reads.
        var back = string.Concat(lines.Select(l => l.Trim()).Select(l =>
            l.StartsWith("1 NOTE ") ? l[7..] : l.StartsWith("2 CONT ") ? "\n" + l[7..] : l[7..]));
        back.Should().Be(note);
    }
}
