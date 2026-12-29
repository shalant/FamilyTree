using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;
using FamilyTree.Shared.DTOs.StoryInvite;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class StoryInviteService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<StoryInviteService> logger,
    IAuditLogService auditLog,
    ICurrentUserService currentUser,
    IEmailSender emailSender,
    IConfiguration config,
    IAuthService authService) : IStoryInviteService
{
    // ─────────────────────────────────────────────────────────────
    //  CREATE INVITE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse> CreateInviteAsync(
        StoryInviteCreateDto dto, string baseUrl, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse.Fail(dtoValidation.Message);

            // A story invite can only be sent about someone already on the tree — see
            // docs/FEATURE_PLAN_INVITE_LINKING_MODAL.md, "Scope Boundary: One-Hop
            // Self-Service Linking." If the subject isn't there yet, the sender adds
            // them first via "Add Person."
            if (dto.PersonId == Guid.Empty)
                return ServiceResponse.Fail("Please add this person to the tree first, then send the invite about them.");

            var invitedByUserId = currentUser.UserId;
            if (invitedByUserId is null)
                return ServiceResponse.Fail("You must be signed in to send an invite.");

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Scoped: an invite about another family's person would email that person's
            // name, photo and years to any address (finding S4, docs/security.md).
            var familyId = currentUser.FamilyId;
            var isSuperUser = currentUser.IsSuperUser;
            var person = await ctx.People.FirstOrDefaultAsync(p => p.Id == dto.PersonId &&
                (isSuperUser || (familyId.HasValue && p.FamilyId == familyId)), ct);
            if (person is null)
                return ServiceResponse.Fail($"Person {dto.PersonId} not found.");

            // The others must be in the same family as the person, for the super-user too: their
            // names go out in the email.
            var alsoIds = dto.AlsoAboutIds.Where(id => id != person.Id).Distinct().ToList();
            var found = await ctx.People.Where(p => alsoIds.Contains(p.Id) && p.FamilyId == person.FamilyId)
                .ToDictionaryAsync(p => p.Id, p => $"{p.FirstName} {p.LastName}".Trim(), ct);
            if (found.Count != alsoIds.Count)
                return ServiceResponse.Fail("Someone you added wasn't found on this family's tree.");

            var ttlDays = config.GetValue("Stories:InviteTtlDays", 30);
            var token = Convert.ToBase64String(
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes(64))
                .Replace("+", "-").Replace("/", "_").TrimEnd('=');

            var invite = new StoryInvite
            {
                Id = Guid.NewGuid(),
                Token = token,
                PersonId = dto.PersonId,
                InvitedEmail = dto.InvitedEmail.Trim(),
                InvitedByUserId = invitedByUserId.Value,
                PersonalNote = dto.PersonalNote,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(ttlDays),
                IsUsed = false,
                AlsoAbout = alsoIds.Select(id => new StoryInvitePerson { PersonId = id }).ToList(),
            };
            ctx.StoryInvites.Add(invite);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Create", "StoryInvite", invite.Id, userId: invitedByUserId);

            var inviterName = await ctx.Users
                .Where(u => u.Id == invitedByUserId)
                .Select(u => u.DisplayName)
                .FirstOrDefaultAsync(ct);

            var personName = $"{person.FirstName} {person.LastName}".Trim();

            var subjects = NameList.Join([personName, .. alsoIds.Select(id => found[id])]);

            var link = $"{baseUrl.TrimEnd('/')}/story/respond/{token}";
            var html = StoryInviteEmailBuilder.Build(
                inviterName: inviterName ?? "A family member",
                personName: personName,
                personPhotoUrl: InvitePhotoUrl(person?.ProfilePhotoUrl, token, baseUrl),
                birthYear: person?.BirthDate?.Year,
                deathYear: person?.DeathDate?.Year,
                personalNote: dto.PersonalNote,
                respondLink: link,
                subjects: subjects);

            try
            {
                await emailSender.SendAsync(
                    invite.InvitedEmail,
                    $"{inviterName ?? "Someone"} would love to hear your memory of {subjects}",
                    html,
                    ct);
            }
            catch (Exception sendEx)
            {
                // The invite row + token are still valid even if the email itself failed
                // to send (e.g. malformed/dead domain rejected at SMTP time) — record the
                // failure for admin visibility rather than losing it in a fire-and-forget call.
                invite.SendFailed = true;
                invite.SendError = sendEx.Message;
                await ctx.SaveChangesAsync(ct);
                logger.LogWarning(sendEx, "Failed to send story invite email to {Email}", invite.InvitedEmail);
            }

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating story invite");
            return ServiceResponse.Fail("An error occurred sending this invite.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET ALL (admin)
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<StoryInviteAdminDto>>> GetAllAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser && !currentUser.IsAdmin)
            return ServiceResponse<List<StoryInviteAdminDto>>.Fail("Only admins can view story invites.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // An invite belongs to its subject's family, or (legacy unlinked invites) to
            // the sender's family (finding S3, docs/security.md).
            var familyId = currentUser.FamilyId;
            var isSuperUser = currentUser.IsSuperUser;
            var invites = await ctx.StoryInvites
                .Where(i => isSuperUser || (familyId.HasValue &&
                    (i.PersonId != null
                        ? ctx.People.Any(p => p.Id == i.PersonId && p.FamilyId == familyId)
                        : ctx.UserFamilies.Any(uf => uf.UserId == i.InvitedByUserId && uf.FamilyId == familyId))))
                .AsNoTracking()
                .Include(i => i.Person)
                .Include(i => i.AlsoAbout).ThenInclude(t => t.Person)
                .Include(i => i.InvitedByUser)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync(ct);

            var result = invites.Select(i => new StoryInviteAdminDto
            {
                Id = i.Id,
                InvitedEmail = i.InvitedEmail,
                PersonId = i.PersonId,
                PersonName = i.Person is not null ? NameList.Join([FullName(i.Person), .. AlsoNames(i)]) : null,
                UnlinkedPersonName = i.UnlinkedPersonName,
                InvitedByDisplayName = i.InvitedByUser?.DisplayName,
                CreatedAt = i.CreatedAt,
                ExpiresAt = i.ExpiresAt,
                IsUsed = i.IsUsed,
                SendFailed = i.SendFailed,
                SendError = i.SendError,
            }).ToList();

            return ServiceResponse<List<StoryInviteAdminDto>>.Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading story invites");
            return ServiceResponse<List<StoryInviteAdminDto>>.Fail(
                "An error occurred loading story invites.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  VALIDATE TOKEN
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryInviteValidationDto>> ValidateTokenAsync(
        string token, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var invite = await ctx.StoryInvites
                .AsNoTracking()
                .Include(i => i.Person)
                .Include(i => i.AlsoAbout).ThenInclude(t => t.Person)
                .Include(i => i.InvitedByUser)
                .FirstOrDefaultAsync(i => i.Token == token, ct);

            if (invite is null)
                return ServiceResponse<StoryInviteValidationDto>.Fail("This invite link is invalid.");

            var isExpired = invite.ExpiresAt < DateTime.UtcNow;

            var result = new StoryInviteValidationDto
            {
                IsValid = !isExpired && !invite.IsUsed,
                IsExpired = isExpired,
                IsUsed = invite.IsUsed,
                PersonId = invite.PersonId,
                PersonName = invite.Person is not null
                    ? $"{invite.Person.FirstName} {invite.Person.LastName}".Trim()
                    : null,
                AlsoAboutNames = AlsoNames(invite),
                PersonPhotoUrl = InvitePhotoUrl(invite.Person?.ProfilePhotoUrl, token),
                BirthYear = invite.Person?.BirthDate?.Year,
                DeathYear = invite.Person?.DeathDate?.Year,
                UnlinkedPersonName = invite.UnlinkedPersonName,
                InvitedByDisplayName = invite.InvitedByUser?.DisplayName,
                PersonalNote = invite.PersonalNote,
            };

            return ServiceResponse<StoryInviteValidationDto>.Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error validating story invite token");
            return ServiceResponse<StoryInviteValidationDto>.Fail(
                "An error occurred validating this invite link.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  SUBMIT RESPONSE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> SubmitResponseAsync(
        StoryInviteResponseDto dto, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse<StoryDto>.Fail(dtoValidation.Message);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var invite = await ctx.StoryInvites
                .Include(i => i.Person)
                .Include(i => i.AlsoAbout).ThenInclude(t => t.Person)
                .FirstOrDefaultAsync(i => i.Token == dto.Token, ct);

            if (invite is null)
                return ServiceResponse<StoryDto>.Fail("This invite link is invalid.");

            if (invite.IsUsed)
                return ServiceResponse<StoryDto>.Fail("A memory has already been submitted for this invite.");

            if (invite.ExpiresAt < DateTime.UtcNow)
                return ServiceResponse<StoryDto>.Fail("This invite link has expired.");

            var displayName = invite.Person is not null
                ? $"{invite.Person.FirstName} {invite.Person.LastName}".Trim()
                : invite.UnlinkedPersonName ?? "this family member";

            var story = new Story
            {
                Id = Guid.NewGuid(),
                PersonId = invite.PersonId,
                UnlinkedPersonName = invite.PersonId.HasValue ? null : invite.UnlinkedPersonName,
                AuthorId = null,
                AuthorName = string.IsNullOrWhiteSpace(dto.AuthorName) ? "Anonymous" : dto.AuthorName.Trim(),
                InviteId = invite.Id,
                Title = string.IsNullOrWhiteSpace(dto.Title) ? $"A memory of {displayName}" : dto.Title.Trim(),
                Body = dto.Body.Trim(),
                IsApproved = false,
                CreatedAt = DateTime.UtcNow,
                AlsoAbout = invite.PersonId is null ? []
                    : invite.AlsoAbout.Select(t => new StoryPerson { PersonId = t.PersonId }).ToList(),
            };
            ctx.Stories.Add(story);

            invite.IsUsed = true;

            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Create", "Story", story.Id, userId: null);

            var userInviteId = (Guid?)null;
            var recipientHasAccount = false;

            if (!string.IsNullOrWhiteSpace(invite.InvitedEmail))
            {
                try
                {
                    // If this email already has an account, the response page should
                    // offer "sign in" instead of minting yet another registration
                    // invite that would just fail with "account already exists."
                    var userExistsResult = await authService.UserExistsAsync(invite.InvitedEmail);
                    recipientHasAccount = userExistsResult.Success && userExistsResult.Data;

                    if (!recipientHasAccount)
                    {
                        // Into the family the story is about (finding S5): the subject's
                        // family, else the sender's. Was always the oldest family.
                        var storyFamilyId = invite.Person?.FamilyId
                            ?? await ctx.UserFamilies.Where(uf => uf.UserId == invite.InvitedByUserId)
                                .OrderBy(uf => uf.JoinedAt).Select(uf => (Guid?)uf.FamilyId).FirstOrDefaultAsync(ct);
                        var inviteResult = await authService.CreateInviteForStoryResponseAsync(invite.InvitedEmail, storyFamilyId);

                        // CreateInviteAsync returns Success=false but a valid Data when an active
                        // invite already exists for this email — that existing Id is still usable.
                        if (inviteResult.Data != Guid.Empty)
                        {
                            userInviteId = inviteResult.Data;
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to auto‑generate user invite for {Email}", invite.InvitedEmail);
                }
            }

            return ServiceResponse<StoryDto>.Ok(new StoryDto
            {
                Id = story.Id,
                PersonId = story.PersonId,
                UnlinkedPersonName = story.UnlinkedPersonName,
                AuthorName = story.AuthorName,
                InviteId = story.InviteId,  // Story invite ID
                UserInviteId = userInviteId,
                RecipientHasAccount = recipientHasAccount,
                RecipientEmail = invite.InvitedEmail,
                Title = story.Title,
                Body = story.Body,
                CreatedAt = story.CreatedAt,
                IsApproved = story.IsApproved,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error submitting story invite response");
            return ServiceResponse<StoryDto>.Fail("An error occurred submitting your memory.");
        }
    }

    private static string FullName(Person p) => $"{p.FirstName} {p.LastName}".Trim();

    private static List<string> AlsoNames(StoryInvite invite) =>
        invite.AlsoAbout.Select(t => FullName(t.Person)).Order(StringComparer.OrdinalIgnoreCase).ToList();

    // The subject's photo for someone who isn't signed in (S8): the invite token unlocks it
    // through /media/invite/{token} (IMediaAccessService), since /media/{blob} needs a
    // signed-in family member. The email needs an absolute URL; the respond page doesn't.
    // A photo that isn't a stored blob (an outside URL) is passed through unchanged.
    public static string? InvitePhotoUrl(string? storedUrl, string token, string? baseUrl = null)
    {
        if (string.IsNullOrWhiteSpace(storedUrl)) return null;
        if (MediaPaths.BlobName(storedUrl) == null) return storedUrl;
        var path = $"{MediaPaths.Prefix}invite/{Uri.EscapeDataString(token)}";
        return baseUrl == null ? path : baseUrl.TrimEnd('/') + path;
    }
}
