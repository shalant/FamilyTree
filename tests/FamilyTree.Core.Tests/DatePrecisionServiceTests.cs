using FamilyTree.Core.Mappers;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// How exactly a date is known is stored beside it and must survive every path (2026-12-24).
public class DatePrecisionServiceTests
{
    private readonly TestDbContextFactory _db = new();
    private readonly FakeCurrentUserService _admin = new() { UserId = Guid.NewGuid(), FamilyId = Guid.NewGuid(), IsAdmin = true };

    private PersonService People() =>
        new(_db, NullLogger<PersonService>.Instance, new FakeAuditLogService(), _admin);

    private async Task<Guid> AddAsync(string first, DateOnly? born, DatePrecision bornP, DateOnly? died = null, DatePrecision diedP = default, params Guid[] former)
    {
        var r = await People().CreateAsync(new PersonUpsertDto
        {
            FirstName = first, LastName = "Test", BirthDate = born, BirthDatePrecision = bornP,
            DeathDate = died, DeathDatePrecision = diedP, FormerSpouseIds = [.. former],
        });
        r.Success.Should().BeTrue(r.Message);
        return r.Data!.Id;
    }

    private async Task<Relationship> MarriageAsync()
    {
        await using var ctx = _db.CreateDbContext();
        return await ctx.Relationships.IgnoreQueryFilters().SingleAsync(r => r.Type == RelationshipType.Spouse);
    }

    [Fact]
    public async Task CreateLoadAndUpdate_KeepIt_AndUnknownPartsAreNeverStored()
    {
        var id = await AddAsync("Ada", new(1920, 6, 9), DatePrecision.AboutYear, new(1990, 3, 17), DatePrecision.Month);

        var loaded = (await People().GetByIdAsync(id)).Data!;
        loaded.BirthDate.Should().Be(new DateOnly(1920, 1, 1));
        loaded.Born.ToString().Should().Be("about 1920");
        loaded.Died.ToString().Should().Be("Mar 1990");

        var dto = PersonMapper.ToUpsertDto(loaded);
        dto.MiddleName = "Mae";
        (await People().UpdateAsync(id, dto)).Success.Should().BeTrue();

        var again = (await People().GetAllAsync()).Data!.Single();
        again.Born.Should().Be(loaded.Born);
        again.Died.Should().Be(loaded.Died);
    }

    [Fact]
    public async Task MakingADateMoreExact_IsJudgedLikeAnyDateChange()
    {
        var parent = await AddAsync("Parent", new(1920, 1, 1), DatePrecision.Year);
        var kid = await People().CreateAsync(new PersonUpsertDto
        {
            FirstName = "Kid", LastName = "Test", BirthDate = new(1920, 1, 1), BirthDatePrecision = DatePrecision.Day, ParentIds = [parent],
        });
        kid.Success.Should().BeFalse("nobody is born on the first possible day of their parent's own year");

        kid = await People().CreateAsync(new PersonUpsertDto
        {
            FirstName = "Kid", LastName = "Test", BirthDate = new(1920, 1, 1), BirthDatePrecision = DatePrecision.Year, ParentIds = [parent],
        });
        kid.Success.Should().BeTrue("1920 and 1920 is odd, which the form asks about, not impossible");

        // The stored date doesn't move; only how exact it is does.
        var dto = PersonMapper.ToUpsertDto((await People().GetByIdAsync(kid.Data!.Id)).Data!);
        dto.BirthDatePrecision = DatePrecision.Day;
        (await People().UpdateAsync(kid.Data.Id, dto)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task AnEndedMarriage_TakesHowExactTheDeathIs_AndFollowsItWhenOnlyThatChanges()
    {
        var first = await AddAsync("First", null, default, new(1950, 1, 1), DatePrecision.AboutYear);
        await AddAsync("Second", null, default, new(1960, 5, 5), DatePrecision.Day, first);

        var m = await MarriageAsync();
        (m.EndDate, m.EndDatePrecision).Should().Be((new DateOnly(1950, 1, 1), DatePrecision.AboutYear));

        var dto = PersonMapper.ToUpsertDto((await People().GetByIdAsync(first)).Data!);
        dto.DeathDatePrecision = DatePrecision.Year;
        (await People().UpdateAsync(first, dto)).Success.Should().BeTrue();

        m = await MarriageAsync();
        (m.EndDate, m.EndDatePrecision).Should().Be((new DateOnly(1950, 1, 1), DatePrecision.Year));
    }

    [Fact]
    public async Task AWeddingDate_SurvivesEditsAndADivorce_AndGoesInTheExport()
    {
        var sue = await AddAsync("Sue", null, default);
        var bob = (await People().CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Test", SpouseIds = [sue] })).Data!.Id;
        (await Links(_admin).SetMarriageDateAsync(bob, sue, new KnownDate(new(1970, 6, 9), DatePrecision.Month))).Success.Should().BeTrue();

        var loaded = (await People().GetByIdAsync(sue)).Data!;
        loaded.Marriages.Should().ContainSingle().Which.Married.ToString().Should().Be("Jun 1970");
        var dto = PersonMapper.ToUpsertDto(loaded);
        (dto.SpouseIds, dto.FormerSpouseIds) = (dto.FormerSpouseIds, dto.SpouseIds);
        (await People().UpdateAsync(sue, dto)).Success.Should().BeTrue();

        var after = (await People().GetByIdAsync(bob)).Data!.Marriages.Should().ContainSingle().Subject;
        after.Ended.Should().BeTrue();
        after.Married.ToString().Should().Be("Jun 1970");
        (await new GedcomExportService(_db, _admin).ExportAsync()).Should().Contain("2 DATE JUN 1970");
    }

    [Fact]
    public async Task AMember_MayDateACoupleTheyAdded_ButNoOther()
    {
        var member = new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = _admin.FamilyId };
        var asMember = new PersonService(_db, NullLogger<PersonService>.Instance, new FakeAuditLogService(), member);
        var sue = await AddAsync("Sue", null, default);
        var ann = await AddAsync("Ann", null, default);
        await People().CreateAsync(new PersonUpsertDto { FirstName = "Al", LastName = "Test", SpouseIds = [ann] });
        var al = (await People().GetByIdAsync(ann)).Data!.SpouseIds!.Single();
        var bob = (await asMember.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Test", SpouseIds = [sue] })).Data!.Id;
        var on = new KnownDate(new(1970, 6, 9), DatePrecision.Day);

        (await Links(member).SetMarriageDateAsync(bob, sue, on)).Success.Should().BeTrue();
        (await Links(member).SetMarriageDateAsync(al, ann, on)).Success.Should().BeFalse();
    }

    private RelationshipService Links(FakeCurrentUserService u) =>
        new(_db, NullLogger<RelationshipService>.Instance, new FakeAuditLogService(), u);

    [Fact]
    public async Task Gedcom_WritesOnlyWhatIsKnown()
    {
        await AddAsync("Day", new(1920, 3, 4), DatePrecision.Day);
        await AddAsync("Month", new(1921, 3, 4), DatePrecision.Month);
        await AddAsync("Year", new(1922, 3, 4), DatePrecision.Year);
        await AddAsync("About", new(1923, 3, 4), DatePrecision.AboutYear);
        await AddAsync("Older", new(1924, 1, 1), DatePrecision.Unspecified);

        var ged = await new GedcomExportService(_db, _admin).ExportAsync();

        ged.ReplaceLineEndings("\n").Split('\n').Where(l => l.StartsWith("2 DATE"))
            .Should().BeEquivalentTo("2 DATE 04 MAR 1920", "2 DATE MAR 1921", "2 DATE 1922", "2 DATE ABT 1923", "2 DATE 1924");
    }
}
