using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class PlacementService(
    IDbContextFactory<AppDbContext> dbFactory,
    IEmailSender emailSender,
    IConfiguration config,
    ILogger<PlacementService> logger,
    ICurrentUserService currentUser) : IPlacementService
{
    public const int MaxWords = 500;
    private const string OwnerOnly = "Only the site owner can place people.";

    public async Task<ServiceResponse> RequestAsync(
        Guid userId, Guid anchorPersonId, string words, string? subjectName = null, CancellationToken ct = default)
    {
        try
        {
            // At sign-up nobody is signed in yet; once somebody is, they speak only for themselves.
            if (currentUser.UserId is { } me && me != userId) return ServiceResponse.Fail("User not found.");
            words = (words ?? "").Trim();
            subjectName = string.IsNullOrWhiteSpace(subjectName) ? null : subjectName.Trim();
            if (words.Length == 0) return ServiceResponse.Fail("Say how you're related, in a few words.");
            if (words.Length > MaxWords) return ServiceResponse.Fail($"That's too long ({MaxWords} characters at most).");
            if (subjectName?.Length > 200) subjectName = subjectName[..200];

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var user = await ctx.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user is null) return ServiceResponse.Fail("User not found.");
            var familyId = await ctx.UserFamilies.Where(uf => uf.UserId == userId)
                .OrderBy(uf => uf.JoinedAt).Select(uf => (Guid?)uf.FamilyId).FirstOrDefaultAsync(ct);
            if (familyId is null || !await ctx.People.AnyAsync(p => p.Id == anchorPersonId && p.FamilyId == familyId, ct))
                return ServiceResponse.Fail("Selected person not found.");
            if (subjectName is null && user.PersonId is { } linked && await ctx.People.AnyAsync(p => p.Id == linked, ct))
                return ServiceResponse.Fail("Your account is already linked to someone on the tree.");

            var open = await ctx.PlacementRequests.IgnoreQueryFilters().FirstOrDefaultAsync(
                r => r.UserId == userId && r.ResolvedAt == null && r.SubjectName == subjectName, ct);
            var isNew = open is null;
            if (open is null)
            {
                open = new PlacementRequest { Id = Guid.NewGuid(), UserId = userId, SubjectName = subjectName };
                ctx.PlacementRequests.Add(open);
            }
            (open.FamilyId, open.AnchorPersonId, open.Words, open.CreatedAt) = (familyId.Value, anchorPersonId, words, DateTime.UtcNow);
            await ctx.SaveChangesAsync(ct);

            // Their words stay on the site; and changing them doesn't send another email.
            if (isNew)
                _ = OwnerMail.SendAsync(emailSender, config, logger, "ArborKin: someone is waiting to be placed on the tree",
                    $"{user.DisplayName ?? user.Email} has said how {(subjectName is null ? "they fit" : $"{subjectName} fits")} into the family. " +
                    "Nothing has been added to the tree. Open Admin, then Users, to read it and place them.");
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error saving a placement request for {UserId}", userId);
            return ServiceResponse.Fail("That couldn't be sent. Please try again.");
        }
    }

    public async Task<ServiceResponse<bool>> AmIWaitingAsync(CancellationToken ct = default)
    {
        try
        {
            if (currentUser.UserId is not { } me) return ServiceResponse<bool>.Ok(false);
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            return ServiceResponse<bool>.Ok(await ctx.PlacementRequests.AnyAsync(
                r => r.UserId == me && r.ResolvedAt == null && r.SubjectName == null, ct));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking for a placement request");
            return ServiceResponse<bool>.Fail("An error occurred checking your place on the tree.");
        }
    }

    public async Task<ServiceResponse<List<PlacementRequestDto>>> GetWaitingAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<PlacementRequestDto>>.Fail(OwnerOnly);
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            // The person they named may since have been deleted; what they said still matters.
            var rows = await ctx.PlacementRequests.IgnoreQueryFilters().AsNoTracking()
                .Where(r => r.ResolvedAt == null).OrderBy(r => r.CreatedAt)
                .Select(r => new { r, r.User.DisplayName, r.User.Email, r.AnchorPerson.FirstName, r.AnchorPerson.LastName })
                .ToListAsync(ct);
            return ServiceResponse<List<PlacementRequestDto>>.Ok([.. rows.Select(x => new PlacementRequestDto
            {
                Id = x.r.Id, UserId = x.r.UserId, UserName = x.DisplayName ?? x.Email ?? "", UserEmail = x.Email ?? "",
                SubjectName = x.r.SubjectName, AnchorPersonId = x.r.AnchorPersonId, AnchorName = $"{x.FirstName} {x.LastName}".Trim(),
                Words = x.r.Words, CreatedAt = x.r.CreatedAt,
            })]);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading placement requests");
            return ServiceResponse<List<PlacementRequestDto>>.Fail("An error occurred loading who is waiting to be placed.");
        }
    }

    public async Task<ServiceResponse> ResolveAsync(Guid id, CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(OwnerOnly);
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var request = await ctx.PlacementRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (request is null) return ServiceResponse.Fail("That request was not found.");
            request.ResolvedAt ??= DateTime.UtcNow;
            await ctx.SaveChangesAsync(ct);
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error resolving placement request {Id}", id);
            return ServiceResponse.Fail("An error occurred. Please try again.");
        }
    }

    /// <summary>The account now has a person, however that came about.</summary>
    internal static async Task ResolveForLinkedUserAsync(AppDbContext ctx, Guid userId)
    {
        foreach (var r in await ctx.PlacementRequests.IgnoreQueryFilters()
                     .Where(r => r.UserId == userId && r.ResolvedAt == null && r.SubjectName == null).ToListAsync())
            r.ResolvedAt = DateTime.UtcNow;
        await ctx.SaveChangesAsync();
    }
}
