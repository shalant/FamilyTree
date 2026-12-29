using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// A relative's document added to the tree as a file (2026-12-27). Made-up names throughout.
public class FamilyFileImportServiceTests
{
    private static readonly Guid Family = Guid.NewGuid(), SuperId = Guid.NewGuid();
    private static readonly Guid Orla = Guid.NewGuid(), Quin = Guid.NewGuid();

    private readonly TestDbContextFactory _db = new();

    private static string Id(int n) => $"00000000-0000-0000-0000-{n:000000000000}";
    private static string Person(int n, string first, string extra = "") =>
        $$"""{"id":"{{Id(n)}}","firstName":"{{first}}","lastName":"Page"{{extra}}}""";
    private static string Link(int a, int b, string type = "Parent", string extra = "") =>
        $$"""{"personAId":"{{Id(a)}}","personBId":"{{Id(b)}}","type":"{{type}}"{{extra}}}""";
    private static string File(string[] people, params string[] links) =>
        $$"""{"people":[{{string.Join(',', people)}}],"relationships":[{{string.Join(',', links)}}]}""";

    // Orla (on the tree, born 1950) with a new husband and child; Quin is on the tree under another name.
    private static readonly string Document = File(
        [Person(1, "Orla", ",\"birthDate\":\"1951-01-01\",\"birthDatePrecision\":\"Year\""),
         Person(2, "Quentin", ",\"aliases\":[\"Quin Page\"]"),
         Person(3, "Cyril"), Person(4, "Tansy", ",\"birthDate\":\"1980-01-01\",\"birthDatePrecision\":\"Year\"")],
        Link(1, 2, "Sibling"), Link(1, 3, "Spouse"), Link(1, 4), Link(3, 4, extra: ",\"check\":\"Which father?\""));

    private async Task SeedAsync()
    {
        await using var ctx = _db.CreateDbContext();
        ctx.Families.Add(new Family { Id = Family, Name = "Page", CreatedAt = DateTime.UtcNow });
        ctx.People.Add(new Person { Id = Orla, FirstName = "Orla", LastName = "Page", FamilyId = Family, BirthDate = new DateOnly(1950, 6, 1) });
        ctx.People.Add(new Person { Id = Quin, FirstName = "Quin", LastName = "Page", FamilyId = Family });
        ctx.Relationships.Add(new Relationship { Id = Guid.NewGuid(), PersonAId = Orla.CompareTo(Quin) < 0 ? Orla : Quin, PersonBId = Orla.CompareTo(Quin) < 0 ? Quin : Orla, Type = RelationshipType.Sibling });
        ctx.Users.Add(new AppUser { Id = SuperId, UserName = "owner@example.com", DisplayName = "Owner", PersonId = Orla });
        await ctx.SaveChangesAsync();
    }

    private FamilyFileImportService Service(ICurrentUserService? user = null) => new(
        _db, user ?? new FakeCurrentUserService { UserId = SuperId, IsSuperUser = true, IsAdmin = true },
        new FakeAuditLogService(), NullLoggerFactory.Instance);

    private async Task<(int People, int Links)> CountAsync()
    {
        await using var ctx = _db.CreateDbContext();
        return (await ctx.People.CountAsync(), await ctx.Relationships.CountAsync());
    }

    [Fact]
    public async Task Preview_ReusesWhoIsThere_AndSavesNothing()
    {
        await SeedAsync();

        var preview = (await Service().PreviewAsync(Document, Family, includeUnconfirmed: false)).Data!;

        preview.New.Should().BeEquivalentTo("Cyril Page", "Tansy Page");
        preview.AlreadyThere.Should().BeEquivalentTo("Orla Page", "Quentin Page (on the tree as Quin Page)");
        preview.LinksAlreadyThere.Should().Be(1);
        preview.NewLinks.Should().Be(2);
        preview.LeftOut.Should().ContainSingle().Which.Should().Contain("Which father?");
        preview.ToCheck.Should().Contain(m => m.Contains("born 1951 in the file, 1950 on the tree"));
        (await CountAsync()).Should().Be((2, 1));
    }

    [Fact]
    public async Task Apply_AddsOnceOnly_AndUndoTakesItBack()
    {
        await SeedAsync();
        var service = Service();

        var added = (await service.ApplyAsync(Document, Family, includeUnconfirmed: true)).Data!;

        added.Refused.Should().BeEmpty();
        added.People.Should().HaveCount(2);
        added.Links.Should().HaveCount(3);
        var again = (await service.PreviewAsync(Document, Family, includeUnconfirmed: true)).Data!;
        again.New.Should().BeEmpty();
        again.NewLinks.Should().Be(0);

        (await service.UndoAsync(added)).Success.Should().BeTrue();
        (await CountAsync()).Should().Be((2, 1));
    }

    [Fact]
    public async Task ANewFamily_LeavesTheTreeAlone()
    {
        await SeedAsync();

        var added = (await Service().ApplyAsync(Document, null, includeUnconfirmed: true)).Data!;

        added.People.Should().HaveCount(4);
        await using var ctx = _db.CreateDbContext();
        (await ctx.People.CountAsync(p => p.FamilyId == Family)).Should().Be(2);
        (await ctx.Families.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task AnImpossibleDeathDate_IsLeftOut_NotThePerson()
    {
        await SeedAsync();
        var file = File([Person(1, "Edith", ",\"birthDate\":\"1901-01-01\",\"deathDate\":\"1867-01-01\",\"hasDied\":true")]);

        var added = (await Service().ApplyAsync(file, Family, false)).Data!;

        added.People.Should().ContainSingle();
        await using var ctx = _db.CreateDbContext();
        var edith = await ctx.People.SingleAsync(p => p.FirstName == "Edith");
        (edith.DeathDate, edith.HasDied).Should().Be(((DateOnly?)null, true));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"people":[]}""")]
    [InlineData("""{"people":[{"id":"00000000-0000-0000-0000-000000000001","firstName":"A"}],"relationships":[]}""")]
    public async Task AFileThatIsNotOne_IsRefused(string json)
    {
        await SeedAsync();
        (await Service().PreviewAsync(json, Family, false)).Success.Should().BeFalse();
        (await Service().ApplyAsync(json, Family, false)).Success.Should().BeFalse();
    }
}
