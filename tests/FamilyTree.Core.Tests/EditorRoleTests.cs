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

// An Editor (2026-12-16) edits anyone in their family and changes relationships, but
// doesn't delete or restore people, moderate stories, or see the admin surfaces. Asked for
// by a cousin who couldn't fix a birth date or a relationship as a Member.
public class EditorRoleTests
{
    private static readonly Guid Family = Guid.NewGuid();
    private static readonly Guid Ada = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid Ben = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid DeletedCal = Guid.Parse("00000000-0000-0000-0000-00000000000c");

    private readonly TestDbContextFactory _db = new();

    private async Task SeedAsync()
    {
        await using var ctx = _db.CreateDbContext();
        ctx.Families.Add(new Family { Id = Family, Name = "Test" });
        ctx.People.AddRange(
            new Person { Id = Ada, FirstName = "Ada", LastName = "Byron", BirthDate = new DateOnly(1815, 12, 10), FamilyId = Family },
            new Person { Id = Ben, FirstName = "Ben", LastName = "Byron", FamilyId = Family },
            new Person { Id = DeletedCal, FirstName = "Cal", LastName = "Byron", FamilyId = Family, DeletedAt = DateTime.UtcNow });
        await ctx.SaveChangesAsync();
    }

    private static FakeCurrentUserService Caller(UserRole role) => new()
    {
        UserId = Guid.NewGuid(), FamilyId = Family,
        IsEditor = role == UserRole.Editor, IsAdmin = role == UserRole.Admin,
    };

    private PersonService People(UserRole role) => new(_db, NullLogger<PersonService>.Instance, new FakeAuditLogService(), Caller(role));
    private RelationshipService Links(UserRole role) => new(_db, NullLogger<RelationshipService>.Instance, new FakeAuditLogService(), Caller(role));

    [Theory]
    [InlineData(UserRole.Member, false)]
    [InlineData(UserRole.Editor, true)]
    [InlineData(UserRole.Admin, true)]
    public async Task EditingSomeoneElsesDateAndLinks_NeedsEditorOrAdmin(UserRole role, bool allowed)
    {
        await SeedAsync();
        var dto = PersonMapper.ToUpsertDto((await People(UserRole.Admin).GetByIdAsync(Ada)).Data!);
        dto.BirthDate = new DateOnly(1815, 12, 11);
        dto.SpouseIds = [Ben];

        var result = await People(role).UpdateAsync(Ada, dto);

        result.Success.Should().Be(allowed, result.Message);
        await using var ctx = _db.CreateDbContext();
        ctx.People.Single(p => p.Id == Ada).BirthDate.Should().Be(allowed ? new DateOnly(1815, 12, 11) : new DateOnly(1815, 12, 10));
        ctx.Relationships.Any().Should().Be(allowed);
    }

    [Theory]
    [InlineData(UserRole.Member, false)]
    [InlineData(UserRole.Editor, true)]
    public async Task ChangingAndRemovingARelationship_NeedsEditorOrAdmin(UserRole role, bool allowed)
    {
        await SeedAsync();
        var link = (await Links(UserRole.Admin).CreateAsync(new RelationshipUpsertDto { PersonAId = Ada, PersonBId = Ben, Type = RelationshipType.Spouse })).Data!;

        var ended = await Links(role).UpdateAsync(link.Id, new RelationshipUpsertDto { PersonAId = Ada, PersonBId = Ben, Type = RelationshipType.Spouse, IsEnded = true });
        var removed = await Links(role).DeleteAsync(link.Id);

        ended.Success.Should().Be(allowed, ended.Message);
        removed.Success.Should().Be(allowed, removed.Message);
    }

    [Fact]
    public async Task AnEditor_CannotDeleteOrRestorePeople()
    {
        await SeedAsync();

        (await People(UserRole.Editor).DeleteAsync(Ben)).Success.Should().BeFalse();
        (await People(UserRole.Editor).RestoreAsync(DeletedCal)).Success.Should().BeFalse();

        await using var ctx = _db.CreateDbContext();
        ctx.People.Count().Should().Be(2, "Ben is still there and Cal still deleted");
    }

    [Theory]
    [InlineData(UserRole.Member, PersonEditAccess.None)]
    [InlineData(UserRole.Editor, PersonEditAccess.AllDetails)]
    [InlineData(UserRole.Admin, PersonEditAccess.Full)]
    public async Task EditAccess_ToSomeoneElse_FollowsTheRole(UserRole role, PersonEditAccess expected)
    {
        await SeedAsync();

        (await People(role).GetEditAccessAsync(Ada)).Data.Should().Be(expected);
    }

    [Fact]
    public async Task AnEditor_GetsNoModerationOrAdminSurfaces()
    {
        await SeedAsync();
        var editor = Caller(UserRole.Editor);

        (await new StoryService(_db, NullLogger<StoryService>.Instance, new FakeAuditLogService(), editor).GetAllAsync()).Success.Should().BeFalse();
        (await new DataCheckService(_db, editor, NullLogger<DataCheckService>.Instance).GetFindingsAsync()).Success.Should().BeFalse();
        (await new AdminUserService(_db, NullLogger<AdminUserService>.Instance, editor).GetAllUsersAsync()).Success.Should().BeFalse();
    }
}
