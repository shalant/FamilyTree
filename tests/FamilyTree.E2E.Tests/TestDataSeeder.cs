using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.E2E.Tests;

/// <summary>
/// Direct-DB test data setup, bypassing the UI for the "arrange" half of a scenario so
/// each test only has to drive (and assert on) the part of the flow it actually cares
/// about. Uses the same connection string as the running app-under-test.
/// </summary>
public sealed class TestDataSeeder(string connectionString)
{
    // EnableRetryOnFailure: same transient-connection-fault class the app itself now
    // retries on (see Program.cs) — a containerized SQL Server can reject a login
    // intermittently right after its health check reports healthy, which showed up in CI
    // as a seeding-step SqlException unrelated to whatever the test actually exercises.
    private AppDbContext NewContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .Options);

    // What a password reset or a role change does to every other session (S7).
    public async Task RotateSecurityStampAsync(string email)
    {
        await using var db = NewContext();
        var user = await db.Users.SingleAsync(u => u.NormalizedEmail == email.ToUpperInvariant());
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();
    }

    public async Task<Guid> CreateFamilyAsync(string name = "Test Family")
    {
        await using var db = NewContext();
        var family = new Family { Id = Guid.NewGuid(), Name = name, CreatedAt = DateTime.UtcNow };
        db.Families.Add(family);
        await db.SaveChangesAsync();
        return family.Id;
    }

    // A minimal Identity row to satisfy a required FK (e.g. StoryInvite.InvitedByUserId)
    // — not meant to ever log in as this user, so no password hash is set.
    public async Task<Guid> CreateUserAsync(string email, string? displayName = null)
    {
        await using var db = NewContext();
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            DisplayName = displayName ?? email,
            CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    public async Task MakeSuperUserAsync(Guid userId)
    {
        await using var db = NewContext();
        (await db.Users.SingleAsync(u => u.Id == userId)).IsSuperUser = true;
        await db.SaveChangesAsync();
    }

    public async Task<List<Person>> GetPeopleAsync(Guid familyId)
    {
        await using var db = NewContext();
        return await db.People.AsNoTracking().Where(p => p.FamilyId == familyId).ToListAsync();
    }

    // Mirrors AuthService.CreateInviteAsync's shape directly against the DB, so the
    // golden-path test doesn't need an authenticated admin browser session just to get
    // a valid invite link — the interesting, historically-fragile part of that flow is
    // everything downstream of a valid invite already existing (see docs/TodoList.md's
    // Golden-Path Walkthrough), not the admin-side invite form itself.
    public async Task<Guid> CreateUserInviteAsync(string email, Guid familyId, int ttlDays = 7, Guid? personId = null, Guid? createdBy = null)
    {
        await using var db = NewContext();
        var invite = new UserInvite
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            FamilyId = familyId,
            PersonId = personId,
            CreatedBy = createdBy,
            RoleToGrant = "Member",
            Token = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                .Replace("+", "-").Replace("/", "_").TrimEnd('='),
            ExpiresAt = DateTime.UtcNow.AddDays(ttlDays),
            CreatedAt = DateTime.UtcNow,
        };
        db.UserInvites.Add(invite);
        await db.SaveChangesAsync();
        return invite.Id;
    }

    // A real login-capable account, pre-linked to a Person and with a focus already set
    // — bypasses LinkToTreeModal entirely, for tests whose subject is something other
    // than the linking flow itself (that flow gets its own dedicated exercise in the
    // golden-path test). Uses Identity's default PasswordHasher directly (no custom
    // hasher is registered in Program.cs) so a real login POST to /auth/do-login
    // against this account succeeds exactly as it would for a normal user.
    // familyId is required, not optional: PersonService.GetAllAsync() deliberately shows
    // a regular (non-super-user) account NOTHING if their FamilyId claim is missing —
    // "must see NOTHING rather than being accidentally treated the same as a super-user"
    // (PersonService.cs) — and that claim is only emitted from a real UserFamily row
    // (AppUserClaimsPrincipalFactory). A linked user with no UserFamily row would log in
    // successfully but see a permanently empty tree regardless of what People exist.
    public async Task<Guid> CreateLinkedUserAsync(string email, string password, Guid personId, Guid familyId, bool isAdmin = false)
    {
        await using var db = NewContext();
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            DisplayName = email,
            Role = isAdmin ? FamilyTree.Shared.Enums.UserRole.Admin : FamilyTree.Shared.Enums.UserRole.Member,
            PersonId = personId,
            FocusPersonId = personId,
            CreatedAt = DateTime.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, password);
        db.Users.Add(user);
        db.UserFamilies.Add(new UserFamily
        {
            UserId = user.Id,
            FamilyId = familyId,
            Role = "Member",
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return user.Id;
    }

    // Written about a typed name, so it isn't linked to anyone on the tree.
    public async Task<Guid> CreateUnlinkedStoryAsync(Guid authorId, string typedName, string title, string body)
    {
        await using var db = NewContext();
        var story = new Story
        {
            Id = Guid.NewGuid(), AuthorId = authorId, UnlinkedPersonName = typedName,
            Title = title, Body = body, IsApproved = true, CreatedAt = DateTime.UtcNow,
        };
        db.Stories.Add(story);
        await db.SaveChangesAsync();
        return story.Id;
    }

    public async Task CreateStoryAsync(Guid personId, string title, string body)
    {
        await using var db = NewContext();
        db.Stories.Add(new Story
        {
            Id = Guid.NewGuid(),
            PersonId = personId,
            Title = title,
            Body = body,
            AuthorName = "A relative",
            IsApproved = true,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    public async Task CreateSavedLayoutAsync(Guid familyId, Dictionary<Guid, double> places)
    {
        await using var db = NewContext();
        db.SavedLayouts.Add(new SavedLayout
        {
            Id = Guid.NewGuid(), FamilyId = familyId, Places = System.Text.Json.JsonSerializer.Serialize(places),
            Score = 1, ShownScore = 2, CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    public async Task CreateParentLinkAsync(Guid parentId, Guid childId)
    {
        await using var db = NewContext();
        db.Relationships.Add(new Relationship
        {
            Id = Guid.NewGuid(),
            PersonAId = parentId,
            PersonBId = childId,
            Type = FamilyTree.Shared.Enums.RelationshipType.Parent,
        });
        await db.SaveChangesAsync();
    }

    public async Task<List<string>> GetDevicesAsync(string email)
    {
        await using var db = NewContext();
        return await (from d in db.UserDevices
                      join u in db.Users on d.UserId equals u.Id
                      where u.Email == email
                      select d.Device).ToListAsync();
    }

    // PersonAId = parent, PersonBId = child for RelationshipType.Parent (PersonMapper's
    // convention, documented in CLAUDE.md's "Canonical Relationship Ordering" section).
    public async Task<List<Person>> GetChildrenAsync(Guid parentPersonId)
    {
        await using var db = NewContext();
        var childIds = await db.Relationships
            .Where(r => r.PersonAId == parentPersonId
                && r.Type == FamilyTree.Shared.Enums.RelationshipType.Parent
                && r.DeletedAt == null)
            .Select(r => r.PersonBId)
            .ToListAsync();
        return await db.People.Where(p => childIds.Contains(p.Id)).ToListAsync();
    }

    public async Task<Guid> CreatePersonAsync(string firstName, string lastName, Guid? familyId = null, DateOnly? birthDate = null)
    {
        await using var db = NewContext();
        var person = new Person
        {
            Id = Guid.NewGuid(),
            FirstName = firstName,
            LastName = lastName,
            FamilyId = familyId,
            BirthDate = birthDate,
            CreatedAt = DateTime.UtcNow,
        };
        db.People.Add(person);
        await db.SaveChangesAsync();
        return person.Id;
    }

    // About a person on the tree when personId is given, else a free-text name.
    /// <summary>A photo row with no file behind it; a test serves the picture itself.</summary>
    public async Task CreatePhotoAsync(Guid personId)
    {
        await using var db = NewContext();
        db.Media.Add(new Medium
        {
            Id = Guid.NewGuid(), PersonId = personId, People = { new MediumPerson { PersonId = personId } },
            Url = $"http://127.0.0.1:10000/devstoreaccount1/media/photo-{Guid.NewGuid()}.png",
            FileName = "old.png", MimeType = "image/png", Type = "photo",
        });
        await db.SaveChangesAsync();
    }

    public async Task<string> CreateStoryInviteAsync(
        string invitedEmail, Guid invitedByUserId, string? unlinkedPersonName, int ttlDays = 30, Guid? personId = null)
    {
        await using var db = NewContext();
        var token = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');
        db.StoryInvites.Add(new StoryInvite
        {
            Id = Guid.NewGuid(),
            Token = token,
            PersonId = personId,
            UnlinkedPersonName = personId.HasValue ? null : unlinkedPersonName,
            InvitedEmail = invitedEmail,
            InvitedByUserId = invitedByUserId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(ttlDays),
        });
        await db.SaveChangesAsync();
        return token;
    }
}
