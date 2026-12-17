using FamilyTree.Core.Mappers;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Edits record what they changed, so a wrong edit can be seen and put back (2026-12-16).
public class AuditChangesTests
{
    private sealed class RecordingAuditLog : IAuditLogService
    {
        public List<(string Action, string Entity, string? Old, string? New)> Entries { get; } = [];

        public Task LogAsync(string action, string entityType, Guid? entityId, string? oldValue = null, string? newValue = null,
            Guid? userId = null, string? ipAddress = null, CancellationToken ct = default)
        {
            Entries.Add((action, entityType, oldValue, newValue));
            return Task.CompletedTask;
        }
    }

    private static readonly Guid Family = Guid.NewGuid();
    private static readonly Guid Ada = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid Ben = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private static async Task<(TestDbContextFactory Db, RecordingAuditLog Log)> SeedAsync()
    {
        var db = new TestDbContextFactory();
        await using var ctx = db.CreateDbContext();
        ctx.Families.Add(new Family { Id = Family, Name = "Test" });
        ctx.People.AddRange(
            new Person { Id = Ada, FirstName = "Ada", LastName = "Byron", BirthDate = new DateOnly(1815, 12, 10), FamilyId = Family },
            new Person { Id = Ben, FirstName = "Ben", LastName = "Byron", FamilyId = Family });
        await ctx.SaveChangesAsync();
        return (db, new RecordingAuditLog());
    }

    private static FakeCurrentUserService Admin() => new() { IsAdmin = true, FamilyId = Family, UserId = Guid.NewGuid() };

    [Fact]
    public async Task PersonUpdate_RecordsOnlyWhatChanged_IncludingALinkItAdded()
    {
        var (db, log) = await SeedAsync();
        var people = new PersonService(db, NullLogger<PersonService>.Instance, log, Admin());
        var dto = PersonMapper.ToUpsertDto((await people.GetByIdAsync(Ada)).Data!);
        dto.BirthDate = new DateOnly(1815, 12, 11);
        dto.SpouseIds = [Ben];

        (await people.UpdateAsync(Ada, dto)).Success.Should().BeTrue();

        var entry = log.Entries.Single(e => e.Action == "Update");
        AuditChanges.Lines(entry.Old, entry.New).Should().Equal(
            "Ada Byron married to Ben Byron: (none) → added",
            "Ada Byron: BirthDate: 1815-12-10 → 1815-12-11");
    }

    [Fact]
    public async Task RelationshipCreateAndDelete_RecordTheLink()
    {
        var (db, log) = await SeedAsync();
        var links = new RelationshipService(db, NullLogger<RelationshipService>.Instance, log, Admin());

        var created = await links.CreateAsync(new RelationshipUpsertDto { PersonAId = Ada, PersonBId = Ben, Type = RelationshipType.Parent });
        (await links.DeleteAsync(created.Data!.Id)).Success.Should().BeTrue();

        AuditChanges.Lines(log.Entries[0].Old, log.Entries[0].New).Should().Equal("Ada Byron parent of Ben Byron: (none) → added");
        AuditChanges.Lines(log.Entries[1].Old, log.Entries[1].New).Should().Equal("Ada Byron parent of Ben Byron: present → (none)");
    }

    [Fact]
    public async Task ASaveThatChangesNothing_RecordsNoValues()
    {
        var (db, log) = await SeedAsync();
        var people = new PersonService(db, NullLogger<PersonService>.Instance, log, Admin());
        var dto = PersonMapper.ToUpsertDto((await people.GetByIdAsync(Ada)).Data!);

        (await people.UpdateAsync(Ada, dto)).Success.Should().BeTrue();

        log.Entries.Single().Old.Should().BeNull();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("not json", "{}")]
    public void OlderRowsWithNoValues_ShowNoLines(string? oldJson, string? newJson) =>
        AuditChanges.Lines(oldJson, newJson).Should().BeEmpty();
}
