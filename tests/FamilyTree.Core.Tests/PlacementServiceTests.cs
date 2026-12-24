using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Sign-up for someone who isn't a parent, child, spouse or sibling of anyone on the tree (2026-12-24).
public class PlacementServiceTests
{
    private const string Words = "Rose's granddaughter, through her son <Mark>";
    private static readonly Guid Family = Guid.NewGuid();

    private sealed class Mailbox : IEmailSender
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = [];
        public bool Fails { get; set; }
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
        {
            if (Fails) throw new InvalidOperationException("SMTP is down");
            Sent.Add((to, subject, htmlBody));
            return Task.CompletedTask;
        }
    }

    private sealed class Site
    {
        public required TestDbContextFactory Db { get; init; }
        public Mailbox Mail { get; } = new();
        public required UserManager<AppUser> Users { get; init; }
        public required Guid Willa { get; init; }
        public required Guid Rose { get; init; }
        private static readonly IConfiguration Config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["SuperUser:Email"] = "owner@example.com" }).Build();

        // At sign-up nobody is signed in, so the default caller has no user and no family.
        public PlacementService Placement(ICurrentUserService? caller = null) =>
            new(Db, Mail, Config, NullLogger<PlacementService>.Instance, caller ?? new FakeCurrentUserService());
        public AuthService Auth(bool owner = false) =>
            new(Users, Config, Db, Mail, NullLogger<AuthService>.Instance, new FakeCurrentUserService { IsSuperUser = owner });
        public static FakeCurrentUserService Owner => new() { UserId = Guid.NewGuid(), IsSuperUser = true };
    }

    private static async Task<Site> SeedAsync()
    {
        var db = new TestDbContextFactory();
        var willa = new AppUser { Id = Guid.NewGuid(), UserName = "willa@example.com", Email = "willa@example.com", DisplayName = "Willa Small", SecurityStamp = "s" };
        var rose = new Person { Id = Guid.NewGuid(), FirstName = "Rose", LastName = "Small", FamilyId = Family, CreatedAt = DateTime.UtcNow };
        var site = new Site { Db = db, Users = TestUserManagerFactory.Create(db), Willa = willa.Id, Rose = rose.Id };
        await using var ctx = site.Db.CreateDbContext();
        ctx.Users.Add(willa);
        ctx.UserFamilies.Add(new UserFamily { UserId = willa.Id, FamilyId = Family, Role = "Member", JoinedAt = DateTime.UtcNow });
        ctx.People.Add(rose);
        await ctx.SaveChangesAsync();
        return site;
    }

    private static async Task MarryRoseAsync(Site site, bool ended)
    {
        await using var ctx = site.Db.CreateDbContext();
        var max = new Person { Id = Guid.NewGuid(), FirstName = "Max", LastName = "Small", FamilyId = Family, CreatedAt = DateTime.UtcNow };
        ctx.People.Add(max);
        var (a, b) = max.Id.CompareTo(site.Rose) < 0 ? (max.Id, site.Rose) : (site.Rose, max.Id);
        ctx.Relationships.Add(new Relationship { Id = Guid.NewGuid(), PersonAId = a, PersonBId = b, Type = RelationshipType.Spouse, IsEnded = ended });
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task ARequest_AddsNothingToTheTree_AndTellsTheOwnerWithoutTheirWords()
    {
        var site = await SeedAsync();

        (await site.Placement().RequestAsync(site.Willa, site.Rose, $"  {Words} ")).Success.Should().BeTrue();

        await using var ctx = site.Db.CreateDbContext();
        (await ctx.People.CountAsync()).Should().Be(1);
        (await ctx.Relationships.CountAsync()).Should().Be(0);
        (await ctx.Users.SingleAsync()).PersonId.Should().BeNull();
        var waiting = (await site.Placement(Site.Owner).GetWaitingAsync()).Data!.Should().ContainSingle().Subject;
        (waiting.UserName, waiting.AnchorName, waiting.Words, waiting.SubjectName).Should().Be(("Willa Small", "Rose Small", Words, null));
        var mail = site.Mail.Sent.Should().ContainSingle().Subject;
        mail.To.Should().Be("owner@example.com");
        mail.Body.Should().Contain("Willa Small").And.NotContain("granddaughter");
    }

    [Fact]
    public async Task AskingAgain_ReplacesTheWords_WithoutAnotherRowOrEmail()
    {
        var site = await SeedAsync();
        await site.Placement().RequestAsync(site.Willa, site.Rose, "a cousin");
        await site.Placement().RequestAsync(site.Willa, site.Rose, Words);
        await site.Placement().RequestAsync(site.Willa, site.Rose, "her brother-in-law", "Bill Small");

        (await site.Placement(Site.Owner).GetWaitingAsync()).Data!.Select(w => (w.SubjectName, w.Words))
            .Should().BeEquivalentTo([((string?)null, Words), ("Bill Small", "her brother-in-law")]);
        site.Mail.Sent.Should().HaveCount(2, "one for Willa, one for Bill");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task NoWords_IsRefused(string? words)
    {
        var site = await SeedAsync();
        (await site.Placement().RequestAsync(site.Willa, site.Rose, words!)).Success.Should().BeFalse();
        (await site.Placement().RequestAsync(site.Willa, site.Rose, new string('x', PlacementService.MaxWords + 1))).Success.Should().BeFalse();
        site.Mail.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedEmail_DoesNotFailTheRequestOrTheSignUp()
    {
        var site = await SeedAsync();
        site.Mail.Fails = true;
        (await site.Placement().RequestAsync(site.Willa, site.Rose, Words)).Success.Should().BeTrue();
        (await site.Auth().LinkUserToTreeAsync(site.Willa, null, "Willa", "Small", site.Rose, "ChildOfConnected")).Success.Should().BeTrue();
    }

    [Fact]
    public async Task TheOwnerLinkingTheAccount_EndsTheWait_AndOpensTheTreeOnThem()
    {
        var site = await SeedAsync();
        await site.Placement().RequestAsync(site.Willa, site.Rose, Words);
        var me = new FakeCurrentUserService { UserId = site.Willa, FamilyId = Family };
        (await site.Placement(me).AmIWaitingAsync()).Data.Should().BeTrue();
        var placed = new Person { Id = Guid.NewGuid(), FirstName = "Willa", LastName = "Small", FamilyId = Family, CreatedAt = DateTime.UtcNow };
        await using (var ctx = site.Db.CreateDbContext()) { ctx.People.Add(placed); await ctx.SaveChangesAsync(); }

        (await site.Auth(owner: true).LinkPersonAsync(site.Willa, placed.Id)).Success.Should().BeTrue();

        (await site.Placement(me).AmIWaitingAsync()).Data.Should().BeFalse();
        (await site.Placement(Site.Owner).GetWaitingAsync()).Data.Should().BeEmpty();
        await using var check = site.Db.CreateDbContext();
        (await check.Users.SingleAsync()).FocusPersonId.Should().Be(placed.Id);
        (await site.Placement().RequestAsync(site.Willa, site.Rose, Words)).Success.Should().BeFalse("they have a place now");
    }

    [Fact]
    public async Task ARequestNamingSomeoneSinceDeleted_IsStillShownToTheOwner()
    {
        var site = await SeedAsync();
        await site.Placement().RequestAsync(site.Willa, site.Rose, Words);
        await using (var ctx = site.Db.CreateDbContext()) { (await ctx.People.SingleAsync()).DeletedAt = DateTime.UtcNow; await ctx.SaveChangesAsync(); }

        var waiting = (await site.Placement(Site.Owner).GetWaitingAsync()).Data!.Should().ContainSingle().Subject;
        (await site.Placement(Site.Owner).ResolveAsync(waiting.Id)).Success.Should().BeTrue();
        (await site.Placement(Site.Owner).GetWaitingAsync()).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task CloseFamily_JoinsAtOnce_AndTheOwnerIsTold()
    {
        var site = await SeedAsync();
        await site.Placement().RequestAsync(site.Willa, site.Rose, "not sure");
        site.Mail.Sent.Clear();

        (await site.Auth().LinkUserToTreeAsync(site.Willa, null, "Willa", "Small", site.Rose, "ChildOfConnected")).Success.Should().BeTrue();

        site.Mail.Sent.Should().ContainSingle().Which.Body.Should().Contain("Willa Small signed up and was added as a child of Rose Small");
        (await site.Placement(Site.Owner).GetWaitingAsync()).Data.Should().BeEmpty("answering properly ends the wait");
    }

    // Found by reading the code, 2026-12-24: sign-up gave a married person a second current spouse.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "Regression")]
    public async Task SigningUpAsTheSpouse_OfSomeoneMarried_IsRefusedUnlessThatMarriageEnded(bool ended)
    {
        var site = await SeedAsync();
        await MarryRoseAsync(site, ended);

        var self = await site.Auth().LinkUserToTreeAsync(site.Willa, null, "Willa", "Small", site.Rose, "Spouse");

        self.Success.Should().Be(ended);
        await using var ctx = site.Db.CreateDbContext();
        (await ctx.People.CountAsync()).Should().Be(ended ? 3 : 2, "a refusal leaves nobody behind");
        if (!ended)
        {
            self.Message.Should().Contain("already recorded as married").And.Contain("Another relative");
            (await site.Auth().CreateUnlinkedPersonAsync("Bill", "Small", site.Rose, "Spouse", site.Willa)).Success.Should().BeFalse();
        }
    }
}
