using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Found 2026-12-24: CreateAsync and UpdateAsync put the lower id first for every kind of link, so a
// parent link was stored backwards, the child as the parent, whenever the child's id was the lower.
[Trait("Category", "Regression")]
public class RelationshipDirectionTests
{
    private static readonly Guid Low = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid High = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private sealed class NoLog : IAuditLogService
    {
        public Task LogAsync(string action, string entityType, Guid? entityId, string? oldValue = null, string? newValue = null,
            Guid? userId = null, string? ipAddress = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static async Task<(TestDbContextFactory Db, RelationshipService Links)> SeedAsync()
    {
        var family = Guid.NewGuid();
        var db = new TestDbContextFactory();
        await using var ctx = db.CreateDbContext();
        ctx.Families.Add(new Family { Id = family, Name = "Test" });
        ctx.People.AddRange(
            new Person { Id = Low, FirstName = "Low", LastName = "Id", FamilyId = family },
            new Person { Id = High, FirstName = "High", LastName = "Id", FamilyId = family });
        await ctx.SaveChangesAsync();
        var admin = new FakeCurrentUserService { IsAdmin = true, FamilyId = family, UserId = Guid.NewGuid() };
        return (db, new RelationshipService(db, NullLogger<RelationshipService>.Instance, new NoLog(), admin));
    }

    [Theory]
    [InlineData(RelationshipType.Parent, true)]
    [InlineData(RelationshipType.Parent, false)]
    [InlineData(RelationshipType.Adopted, true)]
    [InlineData(RelationshipType.Adopted, false)]
    public async Task AParentLink_KeepsWhoIsTheParent(RelationshipType type, bool parentHasTheHigherId)
    {
        var (db, links) = await SeedAsync();
        var (parent, child) = parentHasTheHigherId ? (High, Low) : (Low, High);
        var request = new RelationshipUpsertDto { PersonAId = parent, PersonBId = child, Type = type };

        var created = await links.CreateAsync(request);
        created.Success.Should().BeTrue(created.Message);
        (await links.UpdateAsync(created.Data!.Id, request)).Success.Should().BeTrue();

        await using var ctx = db.CreateDbContext();
        var stored = await ctx.Relationships.SingleAsync();
        (stored.PersonAId, stored.PersonBId).Should().Be((parent, child));
    }

    // Found 2026-12-24 by the write-path fuzz: only the person save refused this.
    [Fact]
    public async Task AParentBornAfterTheirGrandchild_IsRefused()
    {
        var (db, links) = await SeedAsync();
        var grandchild = Guid.NewGuid();
        await using (var ctx = db.CreateDbContext())
        {
            var family = (await ctx.People.FirstAsync()).FamilyId;
            (await ctx.People.SingleAsync(p => p.Id == Low)).BirthDate = new DateOnly(1941, 1, 1);
            ctx.People.Add(new Person { Id = grandchild, FirstName = "Grand", LastName = "Child", FamilyId = family, BirthDate = new DateOnly(1931, 1, 1) });
            ctx.Relationships.Add(new Relationship { Id = Guid.NewGuid(), PersonAId = High, PersonBId = grandchild, Type = RelationshipType.Parent });
            await ctx.SaveChangesAsync();
        }

        var result = await links.CreateAsync(new RelationshipUpsertDto { PersonAId = Low, PersonBId = High, Type = RelationshipType.Parent });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("grandparent");
    }

    [Theory]
    [InlineData(RelationshipType.Spouse)]
    [InlineData(RelationshipType.Sibling)]
    public async Task ATwoWayLink_StaysInOneOrder(RelationshipType type)
    {
        var (db, links) = await SeedAsync();

        (await links.CreateAsync(new RelationshipUpsertDto { PersonAId = High, PersonBId = Low, Type = type })).Success.Should().BeTrue();

        await using var ctx = db.CreateDbContext();
        var stored = await ctx.Relationships.SingleAsync();
        (stored.PersonAId, stored.PersonBId).Should().Be((Low, High));
    }
}
