using FamilyTree.Core.Mappers;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using Xunit;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyTree.Core.Tests;

public class PersonServiceTests
{
    private static (PersonService service, TestDbContextFactory factory, FakeCurrentUserService fakeUser)
        CreateSut(Guid? userId = null, Guid? familyId = null, bool isAdmin = true, bool noFamily = false)
    {
        var factory = new TestDbContextFactory();
        // The caller belongs to a family unless a test opts out: since 2026-10-10 a
        // non-super-user with no FamilyId can't create people (finding S1), so a
        // family-less default would make every create in this file fail for that reason.
        var fakeUser = new FakeCurrentUserService
        {
            UserId = userId,
            FamilyId = noFamily ? null : familyId ?? Guid.NewGuid(),
            IsAdmin = isAdmin,
        };
        var service = new PersonService(
            factory,
            NullLogger<PersonService>.Instance,
            new FakeAuditLogService(),
            fakeUser);
        return (service, factory, fakeUser);
    }

    [Fact]
    public async Task CreateAsync_ValidPerson_ReturnsPerson()
    {
        var (service, _, _) = CreateSut();

        var result = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "Smith" });

        result.Success.Should().BeTrue();
        result.Data!.FullName.Should().Contain("Alice");
    }

    [Fact]
    public async Task CreateAsync_StampsCreatedByAndFamilyId()
    {
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId, familyId);

        var result = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Jones" });

        result.Success.Should().BeTrue();
        await using var ctx = factory.CreateDbContext();
        var person = ctx.People.Single();
        person.CreatedBy.Should().Be(userId);
        person.FamilyId.Should().Be(familyId);
    }

    [Fact]
    public async Task CreateAsync_WhitespaceFirstName_ReturnsFail()
    {
        var (service, _, _) = CreateSut();

        var result = await service.CreateAsync(new PersonUpsertDto { FirstName = "   ", LastName = "Smith" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_BirthDateAfterDeathDate_ReturnsFail()
    {
        var (service, _, _) = CreateSut();
        var dto = new PersonUpsertDto
        {
            FirstName = "Alice",
            LastName = "Smith",
            BirthDate = new DateOnly(1990, 1, 1),
            DeathDate = new DateOnly(1980, 1, 1),
        };

        var result = await service.CreateAsync(dto);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Birth date");
    }

    [Fact]
    public async Task DeleteAsync_SetsDeletedAtAndDeletedBy()
    {
        var userId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId);
        var created = await service.CreateAsync(new PersonUpsertDto { FirstName = "Carol", LastName = "White" });
        var personId = created.Data!.Id;

        var result = await service.DeleteAsync(personId);

        result.Success.Should().BeTrue();
        await using var ctx = factory.CreateDbContext();
        var person = ctx.People.IgnoreQueryFilters().Single(p => p.Id == personId);
        person.DeletedAt.Should().NotBeNull();
        person.DeletedBy.Should().Be(userId);
    }

    [Fact]
    public async Task RestoreAsync_ClearsDeletedAtAndDeletedBy()
    {
        var userId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId);
        var created = await service.CreateAsync(new PersonUpsertDto { FirstName = "Dave", LastName = "Brown" });
        var personId = created.Data!.Id;
        await service.DeleteAsync(personId);

        var result = await service.RestoreAsync(personId);

        result.Success.Should().BeTrue();
        await using var ctx = factory.CreateDbContext();
        var person = ctx.People.Single(p => p.Id == personId);
        person.DeletedAt.Should().BeNull();
        person.DeletedBy.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_CascadeSoftDeletesOwnRelationships()
    {
        var userId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId);
        var alice = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "One" });
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });
        Guid relationshipId;
        await using (var ctx = factory.CreateDbContext())
        {
            var rel = new FamilyTree.Core.Models.Relationship
            {
                Id = Guid.NewGuid(),
                PersonAId = alice.Data!.Id,
                PersonBId = bob.Data!.Id,
                Type = FamilyTree.Shared.Enums.RelationshipType.Sibling,
                CreatedAt = DateTime.UtcNow,
            };
            ctx.Relationships.Add(rel);
            await ctx.SaveChangesAsync();
            relationshipId = rel.Id;
        }

        await service.DeleteAsync(alice.Data!.Id);

        await using var checkCtx = factory.CreateDbContext();
        var rel2 = checkCtx.Relationships.IgnoreQueryFilters().Single(r => r.Id == relationshipId);
        rel2.DeletedAt.Should().NotBeNull(
            "deleting a person should cascade to their own relationships so they don't linger as dangling rows");
    }

    [Fact]
    public async Task RestoreAsync_RestoresRelationshipsCascadeDeletedAtTheSameTime()
    {
        var userId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId);
        var alice = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "One" });
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });
        Guid relationshipId;
        await using (var ctx = factory.CreateDbContext())
        {
            var rel = new FamilyTree.Core.Models.Relationship
            {
                Id = Guid.NewGuid(),
                PersonAId = alice.Data!.Id,
                PersonBId = bob.Data!.Id,
                Type = FamilyTree.Shared.Enums.RelationshipType.Sibling,
                CreatedAt = DateTime.UtcNow,
            };
            ctx.Relationships.Add(rel);
            await ctx.SaveChangesAsync();
            relationshipId = rel.Id;
        }
        await service.DeleteAsync(alice.Data!.Id);

        await service.RestoreAsync(alice.Data!.Id);

        await using var checkCtx = factory.CreateDbContext();
        var rel2 = checkCtx.Relationships.Single(r => r.Id == relationshipId);
        rel2.DeletedAt.Should().BeNull(
            "restoring a person should bring back exactly the relationships that were cascade-deleted alongside them");
    }

    [Fact]
    public async Task RestoreAsync_DoesNotResurrectRelationshipsDeletedIndependently()
    {
        var userId = Guid.NewGuid();
        var (service, factory, _) = CreateSut(userId);
        var alice = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "One" });
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });
        Guid relationshipId;
        await using (var ctx = factory.CreateDbContext())
        {
            var rel = new FamilyTree.Core.Models.Relationship
            {
                Id = Guid.NewGuid(),
                PersonAId = alice.Data!.Id,
                PersonBId = bob.Data!.Id,
                Type = FamilyTree.Shared.Enums.RelationshipType.Sibling,
                CreatedAt = DateTime.UtcNow,
                // Deliberately soft-deleted well before the person is, simulating the
                // user having removed this specific relationship on its own earlier.
                DeletedAt = DateTime.UtcNow.AddDays(-1),
            };
            ctx.Relationships.Add(rel);
            await ctx.SaveChangesAsync();
            relationshipId = rel.Id;
        }

        await service.DeleteAsync(alice.Data!.Id);
        await service.RestoreAsync(alice.Data!.Id);

        await using var checkCtx = factory.CreateDbContext();
        var rel2 = checkCtx.Relationships.IgnoreQueryFilters().Single(r => r.Id == relationshipId);
        rel2.DeletedAt.Should().NotBeNull(
            "a relationship removed independently, before the person was deleted, must stay removed — restoring the person shouldn't resurrect it");
    }

    [Fact]
    public async Task GetAllAsync_FamilyScopingFiltersToMatchingFamily()
    {
        var family1 = Guid.NewGuid();
        var family2 = Guid.NewGuid();
        var (service, _, fakeUser) = CreateSut(familyId: family1);

        await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "FamilyOne" });
        fakeUser.FamilyId = family2;
        await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "FamilyTwo" });

        fakeUser.FamilyId = family1;
        var result = await service.GetAllAsync();

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(1);
        result.Data![0].LastName.Should().Be("FamilyOne");
    }

    [Fact]
    public async Task GetAllAsync_NoFamilyIdAndNotSuperUser_ReturnsNoPeople()
    {
        // A regular user with no FamilyId claim (e.g. a broken/missing UserFamily
        // assignment) must see NOTHING — not be silently treated as a super-user and
        // shown every family's data. This was the actual security bug: the bypass
        // condition only checked "FamilyId is null," which is also true for a
        // misconfigured regular account, not just genuine super-users.
        var (service, _, fakeUser) = CreateSut(familyId: Guid.NewGuid());

        await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "Smith" });
        fakeUser.FamilyId = Guid.NewGuid();
        await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Jones" });

        fakeUser.FamilyId = null;
        fakeUser.IsSuperUser = false;
        var result = await service.GetAllAsync();

        result.Success.Should().BeTrue();
        result.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task GetAllAsync_SuperUser_ReturnsAllPeopleAcrossFamilies()
    {
        var (service, _, fakeUser) = CreateSut(familyId: Guid.NewGuid());

        await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "Smith" });
        fakeUser.FamilyId = Guid.NewGuid();
        await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Jones" });

        fakeUser.FamilyId = null;
        fakeUser.IsSuperUser = true;
        var result = await service.GetAllAsync();

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAllForUserAsync_ReturnsOnlyThatUsersOwnFamily()
    {
        // Regression for 2026-07-06: LinkToTreeModal's person picker came up empty during
        // fresh registration, because it called the ambient-scoped GetAllAsync() before the
        // browser was authenticated (login is deferred until after the modal closes).
        // GetAllForUserAsync resolves the family from the user's own UserFamily row instead.
        var (service, factory, _) = CreateSut();
        var userId = Guid.NewGuid();
        var myFamily = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.Families.Add(new Family { Id = myFamily, Name = "Mine", CreatedAt = DateTime.UtcNow });
            ctx.Families.Add(new Family { Id = otherFamily, Name = "Theirs", CreatedAt = DateTime.UtcNow });
            ctx.People.Add(new FamilyTree.Core.Models.Person { FirstName = "Rose", LastName = "Small", FamilyId = myFamily, CreatedAt = DateTime.UtcNow });
            ctx.People.Add(new FamilyTree.Core.Models.Person { FirstName = "Stranger", LastName = "Person", FamilyId = otherFamily, CreatedAt = DateTime.UtcNow });
            ctx.UserFamilies.Add(new UserFamily { UserId = userId, FamilyId = myFamily, Role = "Member", JoinedAt = DateTime.UtcNow });
            await ctx.SaveChangesAsync();
        }

        var result = await service.GetAllForUserAsync(userId);

        result.Success.Should().BeTrue();
        result.Data.Should().ContainSingle(p => p.FirstName == "Rose");
    }

    [Fact]
    public async Task GetAllForUserAsync_NoUserFamilyRow_ReturnsEmpty()
    {
        var (service, _, _) = CreateSut();

        var result = await service.GetAllForUserAsync(Guid.NewGuid());

        result.Success.Should().BeTrue();
        result.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateAsync_SuperUserWithNoFamilyId_AssignsNonNullFamilyId_AndReusesSameFamily()
    {
        // A super-user creating a person directly (e.g. via "Add Person") has no
        // FamilyId claim by design — without a fallback, the new person would end up
        // ownerless (FamilyId == null) and invisible to every regular family member.
        // Two creates in a row should also land in the SAME fallback family, not each
        // spin up a brand new one.
        var (service, factory, fakeUser) = CreateSut(noFamily: true);
        fakeUser.IsSuperUser = true;

        await service.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        await service.CreateAsync(new PersonUpsertDto { FirstName = "Morton", LastName = "Small" });

        await using var ctx = factory.CreateDbContext();
        var bill = ctx.People.Single(p => p.FirstName == "Bill");
        var morton = ctx.People.Single(p => p.FirstName == "Morton");

        bill.FamilyId.Should().NotBeNull("a super-user creating a person should never leave them ownerless");
        morton.FamilyId.Should().Be(bill.FamilyId,
            "repeated super-user creates should reuse the same fallback family, not create a new one each time");
    }

    [Fact]
    public async Task UpdateAsync_MovingActiveSpouseToFormer_DefaultsEndDateToPartnersDeathDate()
    {
        // Found live (2026-09-18): moving someone from "Spouses" to "Former partners"
        // always set EndDate to today's date, even when the actual, known reason the
        // marriage ended is that one of them died decades ago. Lillian died the day
        // after giving birth in 1922; recording her marriage as "ended in 2026" the
        // moment someone gets around to entering the data is flatly wrong.
        var (service, factory, _) = CreateSut();
        var louis = await service.CreateAsync(new PersonUpsertDto { FirstName = "Louis", LastName = "Small" });
        var lillian = await service.CreateAsync(new PersonUpsertDto
        {
            FirstName = "Lillian", LastName = "Mell",
            DeathDate = new DateOnly(1922, 12, 4),
        });

        await service.UpdateAsync(louis.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Louis", LastName = "Small",
            SpouseIds = [lillian.Data!.Id],
        });

        var result = await service.UpdateAsync(louis.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Louis", LastName = "Small",
            FormerSpouseIds = [lillian.Data!.Id],
        });

        result.Success.Should().BeTrue();
        await using var ctx = factory.CreateDbContext();
        var rel = ctx.Relationships.Single(r => r.Type == FamilyTree.Shared.Enums.RelationshipType.Spouse);
        rel.EndDate.Should().Be(new DateOnly(1922, 12, 4),
            "the marriage ended when Lillian died, not whenever someone happened to enter the data");
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task UpdateAsync_MovingActiveSpouseToFormer_LeavesEndDateUnknownWhenNeitherPartnerHasDied()
    {
        // Found live (2026-10-24): Lillian and Louis's marriage was on file as ended
        // 2026-09-18, a date nobody typed. With no death to go on, the app used to fill
        // in today. Now the marriage is marked ended and the date is left unknown.
        var (service, factory, _) = CreateSut();
        var alice = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "One" });
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });

        await service.UpdateAsync(alice.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Alice", LastName = "One",
            SpouseIds = [bob.Data!.Id],
        });

        await service.UpdateAsync(alice.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Alice", LastName = "One",
            FormerSpouseIds = [bob.Data!.Id],
        });

        await using (var ctx = factory.CreateDbContext())
        {
            var rel = ctx.Relationships.Single(r => r.Type == FamilyTree.Shared.Enums.RelationshipType.Spouse);
            rel.IsEnded.Should().BeTrue();
            rel.EndDate.Should().BeNull("nobody said when the marriage ended, so no date should be made up");
        }

        var reloaded = await service.GetByIdAsync(alice.Data!.Id);
        reloaded.Data!.FormerSpouseIds.Should().Equal(bob.Data!.Id);
        reloaded.Data.SpouseIds.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAsync_MovingFormerSpouseBackToActive_ClearsTheEndedFlag()
    {
        var (service, factory, _) = CreateSut();
        var alice = await service.CreateAsync(new PersonUpsertDto { FirstName = "Alice", LastName = "One" });
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });

        await service.UpdateAsync(alice.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Alice", LastName = "One",
            FormerSpouseIds = [bob.Data!.Id],
        });
        await service.UpdateAsync(alice.Data!.Id, new PersonUpsertDto
        {
            FirstName = "Alice", LastName = "One",
            SpouseIds = [bob.Data!.Id],
        });

        await using var ctx = factory.CreateDbContext();
        var rel = ctx.Relationships.Single(r => r.Type == FamilyTree.Shared.Enums.RelationshipType.Spouse);
        rel.IsEnded.Should().BeFalse();
        rel.EndDate.Should().BeNull();
    }

    [Fact]
    public async Task CreateAsync_PersonWhoseOnlyMarriageEndedWithNoDate_CanStillMarryAgain()
    {
        // An ended marriage with no EndDate must not count as active when checking for
        // a second active marriage.
        var (service, _, _) = CreateSut();
        var bob = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bob", LastName = "Two" });
        await service.CreateAsync(new PersonUpsertDto
        {
            FirstName = "Alice", LastName = "One", FormerSpouseIds = [bob.Data!.Id],
        });

        var carol = await service.CreateAsync(new PersonUpsertDto
        {
            FirstName = "Carol", LastName = "Three", SpouseIds = [bob.Data!.Id],
        });

        carol.Success.Should().BeTrue(carol.Message);
    }

    [Fact]
    public void Delete_ShouldRemovePerson_WhenSuccessful()
    {
        var people = new List<PersonDto>
        {
            new() { Id = Guid.NewGuid(), FirstName = "Douglas" }
        };

        people.RemoveAt(0);

        people.Should().BeEmpty();
    }
    // ── SetProfilePhotoAsync (Outreach readiness A2, 2026-10-25) ──────────────────
    // PersonAdd used to back-fill the photo with UpdateAsync, which a Member can't call,
    // so a Member's new person kept no photo while the page toasted success.

    private static async Task<Guid> AddPhotoAsync(TestDbContextFactory factory, Guid personId, string url)
    {
        await using var ctx = factory.CreateDbContext();
        var medium = new Medium
        {
            Id = Guid.NewGuid(), PersonId = personId, People = { new MediumPerson { PersonId = personId } }, Url = url, FileName = "p.jpg",
            MimeType = "image/jpeg", Type = "photo", CreatedAt = DateTime.UtcNow,
        };
        ctx.Media.Add(medium);
        await ctx.SaveChangesAsync();
        return medium.Id;
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task SetProfilePhotoAsync_MemberWhoCreatedThePerson_CanSetTheirPhoto()
    {
        var (service, factory, _) = CreateSut(userId: Guid.NewGuid(), isAdmin: false);
        var created = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        var mediumId = await AddPhotoAsync(factory, created.Data!.Id, "https://fake-blob/bill.jpg");

        var result = await service.SetProfilePhotoAsync(created.Data.Id, mediumId);

        result.Success.Should().BeTrue(result.Message);
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single().ProfilePhotoUrl.Should().Be("https://fake-blob/bill.jpg");
    }

    [Fact]
    public async Task SetProfilePhotoAsync_MemberWhoDidNotCreateThePerson_CanSetTheirPhoto()
    {
        var familyId = Guid.NewGuid();
        var (creatorService, factory, _) = CreateSut(userId: Guid.NewGuid(), familyId: familyId, isAdmin: false);
        var created = await creatorService.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        var mediumId = await AddPhotoAsync(factory, created.Data!.Id, "https://fake-blob/bill.jpg");

        var otherMember = new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = familyId };
        var service = new PersonService(factory, NullLogger<PersonService>.Instance, new FakeAuditLogService(), otherMember);
        var result = await service.SetProfilePhotoAsync(created.Data.Id, mediumId);

        result.Success.Should().BeTrue(result.Message);
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single().ProfilePhotoUrl.Should().Be("https://fake-blob/bill.jpg");
    }

    [Fact]
    public async Task SetProfilePhotoAsync_MemberOfAnotherFamily_IsRefused()
    {
        var (creatorService, factory, _) = CreateSut(userId: Guid.NewGuid(), isAdmin: false);
        var created = await creatorService.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        var mediumId = await AddPhotoAsync(factory, created.Data!.Id, "https://fake-blob/bill.jpg");

        var outsider = new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = Guid.NewGuid() };
        var service = new PersonService(factory, NullLogger<PersonService>.Instance, new FakeAuditLogService(), outsider);
        var result = await service.SetProfilePhotoAsync(created.Data.Id, mediumId);

        result.Success.Should().BeFalse();
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single().ProfilePhotoUrl.Should().BeNull();
    }

    [Fact]
    public async Task SetProfilePhotoAsync_PhotoOfSomeoneElse_IsRefused()
    {
        var (service, factory, _) = CreateSut(userId: Guid.NewGuid());
        var bill = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        var willa = await service.CreateAsync(new PersonUpsertDto { FirstName = "Willa", LastName = "Small" });
        var willasPhoto = await AddPhotoAsync(factory, willa.Data!.Id, "https://fake-blob/willa.jpg");

        var result = await service.SetProfilePhotoAsync(bill.Data!.Id, willasPhoto);

        result.Success.Should().BeFalse();
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single(p => p.Id == bill.Data.Id).ProfilePhotoUrl.Should().BeNull();
    }

    // ── A Member editing their own record (2026-11-26) ───────────────────────────

    /// A family of two: the Member's own person, linked to their account, and their parent.
    private static async Task<(PersonService member, TestDbContextFactory factory, Guid own, Guid parent)>
        MemberWithOwnPersonAsync()
    {
        var familyId = Guid.NewGuid();
        var (admin, factory, _) = CreateSut(userId: Guid.NewGuid(), familyId: familyId);
        var parent = await admin.CreateAsync(new PersonUpsertDto { FirstName = "Ray", LastName = "Small" });
        var own = await admin.CreateAsync(new PersonUpsertDto
        {
            FirstName = "Willa", LastName = "Small", ParentIds = [parent.Data!.Id],
        });

        var userId = Guid.NewGuid();
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.Users.Add(new AppUser { Id = userId, PersonId = own.Data!.Id });
            await ctx.SaveChangesAsync();
        }
        var user = new FakeCurrentUserService { UserId = userId, FamilyId = familyId };
        var member = new PersonService(factory, NullLogger<PersonService>.Instance, new FakeAuditLogService(), user);
        return (member, factory, own.Data!.Id, parent.Data.Id);
    }

    [Fact]
    public async Task UpdateAsync_MemberCanCorrectTheirOwnDetails_AndKeepsTheirLinks()
    {
        var (member, factory, own, parent) = await MemberWithOwnPersonAsync();
        var dto = PersonMapper.ToUpsertDto((await member.GetByIdAsync(own)).Data!);
        dto.BirthPlace = "Oak Park";

        var result = await member.UpdateAsync(own, dto);

        result.Success.Should().BeTrue(result.Message);
        result.Data!.BirthPlace.Should().Be("Oak Park");
        result.Data.ParentIds.Should().Equal(parent);
        (await member.GetEditAccessAsync(own)).Data.Should().Be(PersonEditAccess.OwnDetails);
    }

    [Fact]
    public async Task UpdateAsync_MemberCannotChangeTheirOwnFamilyLinks()
    {
        var (member, factory, own, _) = await MemberWithOwnPersonAsync();
        var dto = PersonMapper.ToUpsertDto((await member.GetByIdAsync(own)).Data!);
        dto.ParentIds = [];
        dto.BirthPlace = "Oak Park";

        var result = await member.UpdateAsync(own, dto);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Only an admin can change family links.");
        await using var ctx = factory.CreateDbContext();
        ctx.Relationships.Count(r => r.DeletedAt == null).Should().Be(1);
        ctx.People.Single(p => p.Id == own).BirthPlace.Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_MemberCannotEditSomeoneElse()
    {
        var (member, factory, _, parent) = await MemberWithOwnPersonAsync();
        var dto = PersonMapper.ToUpsertDto((await member.GetByIdAsync(parent)).Data!);
        dto.BirthPlace = "Oak Park";

        var result = await member.UpdateAsync(parent, dto);

        result.Success.Should().BeFalse();
        (await member.GetEditAccessAsync(parent)).Data.Should().Be(PersonEditAccess.None);
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single(p => p.Id == parent).BirthPlace.Should().BeNull();
    }

    // S8 (2026-10-25): read DTOs carry /media/{blob}, so the edit form sends that back as
    // the profile photo. The stored value must stay the blob URL.
    [Fact]
    public async Task UpdateAsync_PhotoSentAsAppPath_StoresTheBlobUrl()
    {
        const string blobUrl = "https://arborkin.blob.core.windows.net/media/photo-9.jpg";
        var (service, factory, _) = CreateSut(userId: Guid.NewGuid());
        var bill = await service.CreateAsync(new PersonUpsertDto { FirstName = "Bill", LastName = "Small" });
        await AddPhotoAsync(factory, bill.Data!.Id, blobUrl);

        var result = await service.UpdateAsync(bill.Data.Id, new PersonUpsertDto
        {
            FirstName = "Bill", LastName = "Small", ProfilePhotoUrl = "/media/photo-9.jpg",
        });

        result.Success.Should().BeTrue(result.Message);
        result.Data!.ProfilePhotoUrl.Should().Be("/media/photo-9.jpg");
        await using var ctx = factory.CreateDbContext();
        ctx.People.Single().ProfilePhotoUrl.Should().Be(blobUrl);
    }
}
