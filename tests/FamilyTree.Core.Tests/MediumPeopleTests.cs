using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Medium;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// A photo can show more than one person (docs/FutureFeatures/photo-multiple-people.md).
public class MediumPeopleTests
{
    private const string Url = "https://fake-blob/group.jpg";

    private sealed class World
    {
        public required TestDbContextFactory Db { get; init; }
        public Guid FamilyId, OtherFamilyId, Ann, Ben, Cy, Foreign, Medium, Uploader;
    }

    private static async Task<World> SeedAsync(bool profileIsThisPhoto = false)
    {
        var w = new World
        {
            Db = new TestDbContextFactory(), FamilyId = Guid.NewGuid(), OtherFamilyId = Guid.NewGuid(),
            Ann = Guid.NewGuid(), Ben = Guid.NewGuid(), Cy = Guid.NewGuid(), Foreign = Guid.NewGuid(),
            Medium = Guid.NewGuid(), Uploader = Guid.NewGuid(),
        };
        await using var ctx = w.Db.CreateDbContext();
        Person P(Guid id, string name, Guid family) => new() { Id = id, FirstName = name, LastName = "T", FamilyId = family };
        var ann = P(w.Ann, "Ann", w.FamilyId);
        if (profileIsThisPhoto) ann.ProfilePhotoUrl = Url;
        ctx.People.AddRange(ann, P(w.Ben, "Ben", w.FamilyId), P(w.Cy, "Cy", w.FamilyId), P(w.Foreign, "Fay", w.OtherFamilyId));
        ctx.Media.Add(new Medium
        {
            Id = w.Medium, PersonId = w.Ann, Url = Url, FileName = "group.jpg", MimeType = "image/jpeg",
            Type = "photo", CreatedBy = w.Uploader, CreatedAt = DateTime.UtcNow,
            People = { new MediumPerson { PersonId = w.Ann }, new MediumPerson { PersonId = w.Ben } },
        });
        await ctx.SaveChangesAsync();
        return w;
    }

    private static MediumService Svc(World w, bool admin = false, Guid? user = null) => new(
        w.Db, new FakeBlobStorageService(), NullLogger<MediumService>.Instance, new FakeAuditLogService(),
        new FakeCurrentUserService { UserId = user ?? w.Uploader, FamilyId = w.FamilyId, IsAdmin = admin });

    private static async Task<T> Read<T>(World w, Func<AppDbContext, Task<T>> q)
    {
        await using var ctx = w.Db.CreateDbContext();
        return await q(ctx);
    }

    [Fact]
    public async Task APhoto_AppearsOnEveryTaggedPersonsPage_AndNotOnAnothers()
    {
        var w = await SeedAsync();
        var svc = Svc(w);
        (await svc.GetByPersonIdAsync(w.Ann)).Data!.Select(m => m.Id).Should().Contain(w.Medium);
        (await svc.GetByPersonIdAsync(w.Ben)).Data!.Select(m => m.Id).Should().Contain(w.Medium);
        (await svc.GetByPersonIdAsync(w.Cy)).Data!.Should().BeEmpty();
        (await svc.GetByIdAsync(w.Medium)).Data!.PersonIds.Should().BeEquivalentTo([w.Ann, w.Ben]);
    }

    [Fact]
    public async Task Create_TagsEveryoneNamed()
    {
        var w = await SeedAsync();
        using var stream = new MemoryStream([1, 2, 3]);
        var r = await Svc(w).CreateAsync(new MediumUpsertDto
        {
            PersonId = w.Ann, PersonIds = [w.Ben, w.Cy], FileName = "x.jpg", MimeType = "image/jpeg", Type = "photo",
        }, stream);
        r.Success.Should().BeTrue(r.Message);
        r.Data!.PersonIds.Should().BeEquivalentTo([w.Ann, w.Ben, w.Cy]);
    }

    [Fact]
    public async Task Create_WithAPersonFromAnotherFamily_IsRefusedAndStoresNothing()
    {
        var w = await SeedAsync();
        var before = await Read(w, c => c.Media.CountAsync());
        using var stream = new MemoryStream([1, 2, 3]);
        var r = await Svc(w).CreateAsync(new MediumUpsertDto
        {
            PersonId = w.Ann, PersonIds = [w.Foreign], FileName = "x.jpg", MimeType = "image/jpeg", Type = "photo",
        }, stream);
        r.Success.Should().BeFalse();
        (await Read(w, c => c.Media.CountAsync())).Should().Be(before);
    }

    [Fact]
    public async Task SetPeople_AddsAndRemovesTags()
    {
        var w = await SeedAsync();
        var r = await Svc(w).SetPeopleAsync(w.Medium, [w.Ann, w.Cy]);
        r.Success.Should().BeTrue(r.Message);
        r.Data!.PersonIds.Should().BeEquivalentTo([w.Ann, w.Cy]);
        (await Svc(w).GetByPersonIdAsync(w.Ben)).Data!.Should().BeEmpty();
    }

    [Fact]
    public async Task SetPeople_RefusesAMemberWhoDidNotUploadIt_ButNotTheUploaderOrAnAdmin()
    {
        var w = await SeedAsync();
        (await Svc(w, user: Guid.NewGuid()).SetPeopleAsync(w.Medium, [w.Ann])).Success.Should().BeFalse();
        (await Svc(w).SetPeopleAsync(w.Medium, [w.Ann])).Success.Should().BeTrue();
        (await Svc(w, admin: true, user: Guid.NewGuid()).SetPeopleAsync(w.Medium, [w.Ann, w.Ben])).Success.Should().BeTrue();
    }

    [Fact]
    public async Task SetPeople_NeedsAtLeastOnePerson_AndOnlyFromOneFamily()
    {
        var w = await SeedAsync();
        (await Svc(w).SetPeopleAsync(w.Medium, [])).Success.Should().BeFalse();
        (await Svc(w).SetPeopleAsync(w.Medium, [w.Ann, w.Foreign])).Success.Should().BeFalse();
        (await Read(w, c => c.MediaPeople.CountAsync(t => t.MediumId == w.Medium))).Should().Be(2);
    }

    [Fact]
    public async Task SetPeople_DroppingTheOwner_MovesOwnershipToSomeoneStillInIt()
    {
        var w = await SeedAsync();
        var r = await Svc(w).SetPeopleAsync(w.Medium, [w.Cy]);
        r.Data!.PersonId.Should().Be(w.Cy);
    }

    [Fact]
    public async Task SetPeople_DroppingSomeone_ClearsTheirProfilePhoto()
    {
        var w = await SeedAsync(profileIsThisPhoto: true);
        await Svc(w).SetPeopleAsync(w.Medium, [w.Ben]);
        (await Read(w, c => c.People.SingleAsync(p => p.Id == w.Ann))).ProfilePhotoUrl.Should().BeNull();
    }

    // People are soft-deleted. The photo stays for whoever else is in it, and the deleted
    // person's tag comes back with them.
    [Fact]
    public async Task DeletingTheOwner_KeepsThePhotoForTheOthers_AndRestoreBringsThemBack()
    {
        var w = await SeedAsync();
        await using (var ctx = w.Db.CreateDbContext())
        {
            (await ctx.People.SingleAsync(p => p.Id == w.Ann)).DeletedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync();
        }
        var svc = Svc(w);
        (await svc.GetByPersonIdAsync(w.Ben)).Data!.Select(m => m.Id).Should().Contain(w.Medium);
        (await svc.GetByIdAsync(w.Medium)).Data!.PersonIds.Should().BeEquivalentTo([w.Ben]);

        await using (var ctx = w.Db.CreateDbContext())
        {
            (await ctx.People.IgnoreQueryFilters().SingleAsync(p => p.Id == w.Ann)).DeletedAt = null;
            await ctx.SaveChangesAsync();
        }
        (await svc.GetByIdAsync(w.Medium)).Data!.PersonIds.Should().BeEquivalentTo([w.Ann, w.Ben]);
    }

    [Fact]
    public async Task APhotoOfOnlyDeletedPeople_IsHidden()
    {
        var w = await SeedAsync();
        await using (var ctx = w.Db.CreateDbContext())
        {
            foreach (var p in await ctx.People.Where(p => p.Id == w.Ann || p.Id == w.Ben).ToListAsync())
                p.DeletedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync();
        }
        (await Svc(w).GetByIdAsync(w.Medium)).Success.Should().BeFalse();
    }

    // Found by reasoning, not live: Delete used to clear only the owner's profile photo.
    [Fact]
    public async Task Delete_ClearsTheProfilePhotoOfEveryoneWhoUsedIt()
    {
        var w = await SeedAsync(profileIsThisPhoto: true);
        await using (var ctx = w.Db.CreateDbContext())
        {
            (await ctx.People.SingleAsync(p => p.Id == w.Ben)).ProfilePhotoUrl = Url;
            await ctx.SaveChangesAsync();
        }
        (await Svc(w).DeleteAsync(w.Medium)).Success.Should().BeTrue();
        (await Read(w, c => c.People.Where(p => p.Id == w.Ann || p.Id == w.Ben).Select(p => p.ProfilePhotoUrl).ToListAsync()))
            .Should().OnlyContain(u => u == null);
    }

    [Fact]
    public async Task TaggedPersonCanUseThePhotoAsTheirProfilePhoto_ButNotSomeoneElseInThePhoto()
    {
        var w = await SeedAsync();
        var people = new PersonService(w.Db, NullLogger<PersonService>.Instance, new FakeAuditLogService(),
            new FakeCurrentUserService { UserId = w.Uploader, FamilyId = w.FamilyId });
        (await people.SetProfilePhotoAsync(w.Ben, w.Medium)).Success.Should().BeTrue();
        (await people.SetProfilePhotoAsync(w.Cy, w.Medium)).Success.Should().BeFalse();
    }
}
