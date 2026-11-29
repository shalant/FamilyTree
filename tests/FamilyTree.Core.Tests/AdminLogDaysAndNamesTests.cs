using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Seen live 2026-11-28: an action at 9:44 PM Central showed as "Nov 29, 3:44 AM", and the Admin
// screens named what had changed only by an ID fragment.
public class AdminLogDaysAndNamesTests
{
    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");
    private static readonly FakeCurrentUserService SuperUser = new() { UserId = Guid.NewGuid(), IsSuperUser = true };

    private static AuditLog Entry(Guid user, DateTime utc, Guid? entity = null) =>
        new() { Id = Guid.NewGuid(), UserId = user, Action = "Update", EntityType = "Person", EntityId = entity, Timestamp = utc };

    [Fact]
    [Trait("Category", "Regression")]
    public async Task AnEveningAction_IsCountedOnTheViewersDay()
    {
        var db = new TestDbContextFactory();
        var user = Guid.NewGuid();
        await using (var ctx = db.CreateDbContext())
        {
            ctx.AuditLogs.AddRange(
                Entry(user, new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc)),  // noon Central
                Entry(user, new DateTime(2026, 11, 29, 3, 44, 0, DateTimeKind.Utc)),  // 9:44 PM the 28th
                Entry(user, new DateTime(2026, 11, 29, 6, 30, 0, DateTimeKind.Utc))); // 12:30 AM the 29th
            await ctx.SaveChangesAsync();
        }
        var svc = new AdminActivityService(db, NullLogger<AdminActivityService>.Instance, SuperUser);

        var days = (await svc.GetRecentActivityAsync(Central)).Data!;

        days.Select(d => (d.Date, d.ActionCount)).Should().Equal(
            (new DateOnly(2026, 11, 29), 1), (new DateOnly(2026, 11, 28), 2));
        (await svc.GetActivityAuditLogsAsync(user, new DateOnly(2026, 11, 28), Central)).Data!
            .Should().HaveCount(2);
    }

    [Fact]
    public async Task EntriesAreNamed_IncludingDeletedPeopleAndLinks_AndUnknownIdsAreLeftOut()
    {
        var db = new TestDbContextFactory();
        Person ada = new() { Id = Guid.NewGuid(), FirstName = "Ada", LastName = "Byron", DeletedAt = DateTime.UtcNow };
        Person ben = new() { Id = Guid.NewGuid(), FirstName = "Ben", LastName = "Byron" };
        Relationship link = new() { Id = Guid.NewGuid(), PersonAId = ada.Id, PersonBId = ben.Id, Type = FamilyTree.Shared.Enums.RelationshipType.Parent };
        Medium photo = new() { Id = Guid.NewGuid(), PersonId = ben.Id, Url = "u", FileName = "f.jpg" };
        var gone = Guid.NewGuid();
        await using (var ctx = db.CreateDbContext())
        {
            ctx.AddRange(ada, ben, link, photo);
            await ctx.SaveChangesAsync();
        }
        var svc = new AdminAuditService(db, NullLogger<AdminAuditService>.Instance, SuperUser);

        var names = (await svc.GetSubjectNamesAsync(
            new[] { ada.Id, link.Id, photo.Id, gone }.Select(id => Entry(Guid.NewGuid(), DateTime.UtcNow, id)).ToList())).Data!;

        names[ada.Id].Should().Be("Ada Byron");
        names[link.Id].Should().Be("Ada Byron and Ben Byron (Parent)");
        names[photo.Id].Should().Be("File for Ben Byron");
        names.Should().NotContainKey(gone);
    }
}
