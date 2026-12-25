using System.Text.Json;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class AuthService(
    UserManager<AppUser> userManager,
    IConfiguration config,
    IDbContextFactory<AppDbContext> dbFactory,
    IEmailSender emailSender,
    ILogger<AuthService> logger,
    ICurrentUserService currentUser) : IAuthService
{
    // Invite, password-reset and account-link management is SuperUser-only (finding S2,
    // docs/security.md, 2026-10-10): a pending reset's Id is a working reset link and the
    // lists span every family.
    private const string SuperUserOnly = "Only the site owner can manage user accounts.";

    private static readonly string[] RegistrationModes = ["Open", "InviteOnly", "Closed"];

    // Fails closed (S9, docs/security.md, 2026-10-25): a missing, misspelled or mis-cased
    // value used to mean Open, so one typo in App Service config let anyone sign up. Case
    // and spaces are forgiven; anything unrecognised means InviteOnly. Always returns one of
    // the three canonical names, so callers can compare with ==.
    public string GetRegistrationMode()
    {
        var configured = config["Auth:RegistrationMode"]?.Trim();
        var mode = RegistrationModes.FirstOrDefault(m =>
            string.Equals(m, configured, StringComparison.OrdinalIgnoreCase));
        if (mode != null) return mode;

        logger.LogWarning(
            "Auth:RegistrationMode is {Configured}; expected Open, InviteOnly or Closed. Using InviteOnly.",
            configured == null ? "not set" : $"\"{configured}\"");
        return "InviteOnly";
    }

    public async Task<ServiceResponse<Guid>> RegisterAsync(
        string firstName, string lastName, string email, string password,
        Guid? inviteId = null)
    {
        try
        {
            var mode = GetRegistrationMode();

            if (mode == "Closed")
                return ServiceResponse<Guid>.Fail("Registration is currently closed. Contact the administrator.");

            if (mode == "InviteOnly" && !inviteId.HasValue)
                return ServiceResponse<Guid>.Fail("An invitation is required. Ask the administrator for an invite link.");

            // Honour a supplied invite in every mode: in Open mode it used to be ignored,
            // so the invitee joined the default (oldest) family instead of the invite's
            // and the invite stayed reusable (finding S5, docs/security.md).
            UserInvite? matchedInvite = null;
            if (inviteId.HasValue)
            {
                await using var ctx = await dbFactory.CreateDbContextAsync();
                matchedInvite = await ctx.UserInvites.FirstOrDefaultAsync(i =>
                    i.Id == inviteId.Value
                    && i.Email.ToLower() == email.ToLower()
                    && i.AcceptedAt == null
                    && i.CancelledAt == null
                    && i.ExpiresAt > DateTime.UtcNow);

                // In Open mode a stale link just falls back to an ordinary signup.
                if (matchedInvite == null && mode == "InviteOnly")
                    return ServiceResponse<Guid>.Fail("This invitation is invalid, expired, or for a different email address.");
            }

            var existing = await userManager.FindByEmailAsync(email);
            if (existing != null)
                return ServiceResponse<Guid>.Fail("An account with this email already exists.");

            var user = new AppUser
            {
                UserName    = email,
                Email       = email,
                DisplayName = $"{firstName} {lastName}".Trim(),
                CreatedAt   = DateTime.UtcNow,
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
                return ServiceResponse<Guid>.Fail(result.Errors.First().Description);

            // Every registered user needs a UserFamily row, or every family-scoping check
            // in the app (PersonService.GetAllAsync etc.) treats them as having no FamilyId
            // claim at all — indistinguishable from a broken account, so they'd see nothing.
            await using (var ctx = await dbFactory.CreateDbContextAsync())
            {
                Guid familyId;
                if (matchedInvite != null)
                {
                    var invite = await ctx.UserInvites.FindAsync(matchedInvite.Id);
                    if (invite != null)
                        invite.AcceptedAt = DateTime.UtcNow;
                    familyId = invite?.FamilyId ?? await GetOrCreateDefaultFamilyIdAsync(ctx);
                }
                else
                {
                    familyId = await GetOrCreateDefaultFamilyIdAsync(ctx);
                }

                ctx.UserFamilies.Add(new UserFamily
                {
                    UserId = user.Id,
                    FamilyId = familyId,
                    Role = "Member",
                    JoinedAt = DateTime.UtcNow,
                });

                await ctx.SaveChangesAsync();
            }

            await LinkInvitedPersonAsync(user, matchedInvite);

            return ServiceResponse<Guid>.Ok(user.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RegisterAsync failed for email {Email}", email);
            return ServiceResponse<Guid>.Fail("Registration failed. Please try again.");
        }
    }

    public const string NoInviteForExternalSignIn = "No invitation for this address.";
    public const string RegistrationClosed = "Registration is closed.";

    public async Task<ServiceResponse<Guid>> RegisterExternalAsync(
        string email, string firstName, string lastName, bool emailVerified)
    {
        try
        {
            var mode = GetRegistrationMode();
            if (mode == "Closed") return ServiceResponse<Guid>.Fail(RegistrationClosed);

            await using var ctx = await dbFactory.CreateDbContextAsync();

            // The address is the whole credential here (there's no invite link in hand),
            // so only an address Google has verified can claim an invite.
            var normalized = email.Trim().ToLower();
            var invite = emailVerified
                ? await ctx.UserInvites
                    .Where(i => i.Email.ToLower() == normalized
                        && i.AcceptedAt == null
                        && i.CancelledAt == null
                        && i.ExpiresAt > DateTime.UtcNow)
                    .OrderByDescending(i => i.CreatedAt)
                    .FirstOrDefaultAsync()
                : null;

            if (invite == null && mode == "InviteOnly")
                return ServiceResponse<Guid>.Fail(NoInviteForExternalSignIn);

            var user = new AppUser
            {
                UserName       = email,
                Email          = email,
                DisplayName    = $"{firstName} {lastName}".Trim(),
                EmailConfirmed = emailVerified,
                CreatedAt      = DateTime.UtcNow,
            };
            var created = await userManager.CreateAsync(user);
            if (!created.Succeeded)
                return ServiceResponse<Guid>.Fail(created.Errors.First().Description);

            if (invite != null) invite.AcceptedAt = DateTime.UtcNow;
            ctx.UserFamilies.Add(new UserFamily
            {
                UserId   = user.Id,
                FamilyId = invite?.FamilyId ?? await GetOrCreateDefaultFamilyIdAsync(ctx),
                Role     = "Member",
                JoinedAt = DateTime.UtcNow,
            });
            await ctx.SaveChangesAsync();

            await LinkInvitedPersonAsync(user, invite);

            return ServiceResponse<Guid>.Ok(user.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RegisterExternalAsync failed for email {Email}", email);
            return ServiceResponse<Guid>.Fail("Registration failed. Please try again.");
        }
    }

    // Links a new account to the person its invite named. Best-effort and safe to skip: the
    // person must still be on the tree, in the invite's family, and held by no other account;
    // otherwise the account is left unlinked and the sign-up shows the ordinary "Who are you?"
    // step, so a stale invite can never fail a registration or take over someone else's record.
    private async Task LinkInvitedPersonAsync(AppUser user, UserInvite? invite)
    {
        if (invite?.PersonId is not { } personId) return;
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var free = await ctx.People.AnyAsync(p => p.Id == personId && p.FamilyId == invite.FamilyId)
                && !await ctx.Users.AnyAsync(u => u.PersonId == personId);
            if (!free) return;

            user.PersonId = personId;
            var updated = await userManager.UpdateAsync(user);
            if (!updated.Succeeded)
                logger.LogWarning("Could not link new account {UserId} to invited person {PersonId}: {Error}",
                    user.Id, personId, updated.Errors.FirstOrDefault()?.Description);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not link new account {UserId} to invited person {PersonId}", user.Id, personId);
        }
    }

    private static async Task<Guid> GetOrCreateDefaultFamilyIdAsync(AppDbContext ctx)
    {
        // Deterministically the oldest family — with more than one Family row now
        // possible (e.g. a separate test/demo family), an unordered FirstOrDefault
        // would pick an arbitrary one instead of the original/primary family.
        var family = await ctx.Families.OrderBy(f => f.CreatedAt).FirstOrDefaultAsync();
        if (family == null)
        {
            family = new Family { Name = "My Family", CreatedAt = DateTime.UtcNow };
            ctx.Families.Add(family);
            await ctx.SaveChangesAsync();
        }
        return family.Id;
    }

    public async Task<ServiceResponse<bool>> UserExistsAsync(string email)
    {
        try
        {
            var exists = await userManager.FindByEmailAsync(email) != null;
            return ServiceResponse<bool>.Ok(exists);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "UserExistsAsync failed for email {Email}", email);
            return ServiceResponse<bool>.Fail("Failed to check user existence.");
        }
    }

    public async Task<ServiceResponse> LinkPersonAsync(Guid userId, Guid? personId)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(SuperUserOnly);

        try
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return ServiceResponse.Fail("User not found.");

            // Just placed: their tree opens on them, not on the relative they named while waiting.
            if (user.PersonId is null && personId.HasValue) user.FocusPersonId = personId;
            user.PersonId = personId;
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded) return ServiceResponse.Fail(result.Errors.First().Description);

            if (personId.HasValue)
            {
                await using var ctx = await dbFactory.CreateDbContextAsync();
                await PlacementService.ResolveForLinkedUserAsync(ctx, userId);
                await ctx.SaveChangesAsync();
            }
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LinkPersonAsync failed for userId {UserId}", userId);
            return ServiceResponse.Fail("Failed to link person.");
        }
    }

    public async Task<ServiceResponse<Guid>> CreateInviteAsync(string email, Guid? personId = null)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<Guid>.Fail(SuperUserOnly);
        return await CreateInviteCoreAsync(email, familyId: null, personId: personId, inviterId: currentUser.UserId);
    }

    public async Task<ServiceResponse> SendInviteEmailAsync(Guid inviteId, string baseUrl)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(SuperUserOnly);
        if (string.IsNullOrWhiteSpace(baseUrl)) return ServiceResponse.Fail("Couldn't work out the site address for the link.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invite = await ctx.UserInvites.FirstOrDefaultAsync(i => i.Id == inviteId);
            if (invite == null || invite.AcceptedAt != null || invite.CancelledAt != null
                || invite.ExpiresAt <= DateTime.UtcNow)
                return ServiceResponse.Fail("That invite is no longer open.");

            var inviterId = currentUser.UserId;
            var inviterName = inviterId == null ? null
                : await ctx.Users.Where(u => u.Id == inviterId).Select(u => u.DisplayName).FirstOrDefaultAsync();
            inviterName = string.IsNullOrWhiteSpace(inviterName) ? "A family member" : inviterName;

            var daysLeft = Math.Max(1, (int)Math.Ceiling((invite.ExpiresAt - DateTime.UtcNow).TotalDays));
            var link = $"{baseUrl.TrimEnd('/')}/register?invite={invite.Id}";
            var html = UserInviteEmailBuilder.Build(inviterName, link, daysLeft);

            try
            {
                await emailSender.SendAsync(invite.Email, $"{inviterName} has invited you to ArborKin", html);
            }
            catch (Exception sendEx)
            {
                logger.LogWarning(sendEx, "Failed to send admin invite email to {Email}", invite.Email);
                return ServiceResponse.Fail("The email couldn't be sent. The invite is still valid: copy the link and send it yourself.");
            }

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SendInviteEmailAsync failed for invite {InviteId}", inviteId);
            return ServiceResponse.Fail("Failed to send the invite email.");
        }
    }

    // Not caller-gated: StoryInviteService.SubmitResponseAsync runs in the anonymous
    // /story/respond circuit and offers the responder an account. Only server-side code
    // reaches it with an email taken from an existing StoryInvite row.
    // An address that already has an open invite (sent from Admin > Users, or by an
    // earlier story) gets that invite back: failing here left the response page's
    // "Create a free account" button pointing at /register?invite= with no ID, a dead
    // end in invite-only mode (A6, 2026-10-25).
    public Task<ServiceResponse<Guid>> CreateInviteForStoryResponseAsync(string email, Guid? familyId) =>
        CreateInviteCoreAsync(email, familyId, reuseOpenInvite: true);

    private async Task<ServiceResponse<Guid>> CreateInviteCoreAsync(
        string email, Guid? familyId, bool reuseOpenInvite = false, Guid? personId = null, Guid? inviterId = null)
    {
        try
        {
            var ttlDays = config.GetValue("Auth:InviteTtlDays", 7);

            await using var ctx = await dbFactory.CreateDbContextAsync();

            // An invite for a named person joins their family and claims only a person nobody
            // else holds: one with an account, or with another open invite, would make the
            // second sign-up either steal the link or silently fail to get it.
            if (personId.HasValue)
            {
                var person = await ctx.People.FirstOrDefaultAsync(p => p.Id == personId.Value);
                if (person == null || person.FamilyId == null)
                    return ServiceResponse<Guid>.Fail("That person is not on the tree.");
                if (await ctx.Users.AnyAsync(u => u.PersonId == personId.Value))
                    return ServiceResponse<Guid>.Fail(
                        $"{person.FirstName} {person.LastName} already has an account.");
                if (await ctx.UserInvites.AnyAsync(i => i.PersonId == personId.Value
                        && i.AcceptedAt == null && i.CancelledAt == null && i.ExpiresAt > DateTime.UtcNow))
                    return ServiceResponse<Guid>.Fail(
                        $"{person.FirstName} {person.LastName} already has an open invite. Cancel it first to send another.");
                familyId = person.FamilyId;
            }

            var existing = await ctx.UserInvites.FirstOrDefaultAsync(i =>
                i.Email.ToLower() == email.ToLower()
                && i.AcceptedAt == null
                && i.CancelledAt == null
                && i.ExpiresAt > DateTime.UtcNow);

            if (existing != null && reuseOpenInvite)
                return ServiceResponse<Guid>.Ok(existing.Id);
            if (existing != null)
                return ServiceResponse<Guid>.Fail(
                    "An active invite already exists for this email — use the existing link below.");

            var inviteFamilyId = familyId ?? await GetOrCreateDefaultFamilyIdAsync(ctx);

            var token = Convert.ToBase64String(
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                .Replace("+", "-").Replace("/", "_").TrimEnd('=');

            var invite = new UserInvite
            {
                Id          = Guid.NewGuid(),
                Email       = email.Trim().ToLower(),
                FamilyId    = inviteFamilyId,
                RoleToGrant = "Member",
                PersonId    = personId,
                // Only an account that exists: the dev sign-in bypass has none, and the column is a key.
                CreatedBy   = await ctx.Users.AnyAsync(u => u.Id == inviterId) ? inviterId : null,
                Token       = token,
                ExpiresAt   = DateTime.UtcNow.AddDays(ttlDays),
                CreatedAt   = DateTime.UtcNow,
            };
            ctx.UserInvites.Add(invite);
            await ctx.SaveChangesAsync();

            return ServiceResponse<Guid>.Ok(invite.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CreateInviteAsync failed for email {Email}", email);
            return ServiceResponse<Guid>.Fail("Failed to create invite.");
        }
    }

    public async Task<ServiceResponse<List<UserInvite>>> GetPendingInvitesAsync()
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<UserInvite>>.Fail(SuperUserOnly);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invites = await ctx.UserInvites
                .Where(i => i.AcceptedAt == null && i.CancelledAt == null && i.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();
            return ServiceResponse<List<UserInvite>>.Ok(invites);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetPendingInvitesAsync failed");
            return ServiceResponse<List<UserInvite>>.Fail("Failed to retrieve invites.");
        }
    }

    public async Task<ServiceResponse> CancelInviteAsync(Guid inviteId)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(SuperUserOnly);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invite = await ctx.UserInvites.FindAsync(inviteId);
            if (invite == null)
                return ServiceResponse.Fail("Invite not found.");
            invite.CancelledAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync();
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CancelInviteAsync failed for inviteId {InviteId}", inviteId);
            return ServiceResponse.Fail("Failed to cancel invite.");
        }
    }

    public async Task<ServiceResponse<UserInvite?>> ValidateInviteAsync(Guid inviteId)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invite = await ctx.UserInvites.FirstOrDefaultAsync(i =>
                i.Id == inviteId
                && i.AcceptedAt == null
                && i.CancelledAt == null
                && i.ExpiresAt > DateTime.UtcNow);
            return ServiceResponse<UserInvite?>.Ok(invite);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ValidateInviteAsync failed for inviteId {InviteId}", inviteId);
            return ServiceResponse<UserInvite?>.Fail("Failed to validate invite.");
        }
    }

    public async Task<ServiceResponse<InvitedPersonName?>> GetInvitedPersonNameAsync(Guid inviteId)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invite = await ctx.UserInvites.FirstOrDefaultAsync(i =>
                i.Id == inviteId
                && i.AcceptedAt == null
                && i.CancelledAt == null
                && i.ExpiresAt > DateTime.UtcNow);
            if (invite?.PersonId is not { } personId
                || await ctx.Users.AnyAsync(u => u.PersonId == personId))
                return ServiceResponse<InvitedPersonName?>.Ok(null);

            var name = await ctx.People
                .Where(p => p.Id == personId && p.FamilyId == invite.FamilyId)
                .Select(p => new InvitedPersonName(p.FirstName, p.LastName))
                .FirstOrDefaultAsync();
            return ServiceResponse<InvitedPersonName?>.Ok(name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetInvitedPersonNameAsync failed for inviteId {InviteId}", inviteId);
            return ServiceResponse<InvitedPersonName?>.Fail("Failed to read the invite.");
        }
    }

    public async Task<ServiceResponse<InviteWelcome?>> GetInviteWelcomeAsync(Guid inviteId)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var invite = await ctx.UserInvites.FirstOrDefaultAsync(i =>
                i.Id == inviteId
                && i.AcceptedAt == null
                && i.CancelledAt == null
                && i.ExpiresAt > DateTime.UtcNow);
            if (invite?.CreatedBy is not { } inviterId)
                return ServiceResponse<InviteWelcome?>.Ok(null);

            var inviter = await ctx.Users.Where(u => u.Id == inviterId).Select(u => u.DisplayName).FirstOrDefaultAsync();
            var inviterFirst = inviter?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (inviterFirst is null)
                return ServiceResponse<InviteWelcome?>.Ok(null);
            // Some accounts have an address for a name; never greet anyone with one.
            if (inviterFirst.Contains('@')) inviterFirst = "Your family";

            var invited = await GetInvitedPersonNameAsync(inviteId);
            var people = await ctx.People.CountAsync(p => p.FamilyId == invite.FamilyId && p.DeletedAt == null);
            return ServiceResponse<InviteWelcome?>.Ok(new InviteWelcome(invited.Data?.FirstName, inviterFirst, people));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetInviteWelcomeAsync failed for inviteId {InviteId}", inviteId);
            return ServiceResponse<InviteWelcome?>.Fail("Failed to read the invite.");
        }
    }

    public async Task<ServiceResponse> SaveFocusPersonAsync(Guid userId, Guid? personId)
    {
        try
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return ServiceResponse.Fail("User not found.");
            user.FocusPersonId = personId;
            var result = await userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResponse.Ok()
                : ServiceResponse.Fail(result.Errors.First().Description);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SaveFocusPersonAsync failed for userId {UserId}", userId);
            return ServiceResponse.Fail("Failed to save focus person.");
        }
    }

    public async Task<ServiceResponse<Guid?>> GetFocusPersonIdAsync(Guid userId)
    {
        try
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            return ServiceResponse<Guid?>.Ok(user?.FocusPersonId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetFocusPersonIdAsync failed for userId {UserId}", userId);
            return ServiceResponse<Guid?>.Fail("Failed to retrieve focus person.");
        }
    }

    public const int ResetRequestsPerHour = 3;

    public async Task<ServiceResponse> RequestPasswordResetAsync(string email, string? baseUrl = null)
    {
        try
        {
            var user = await userManager.FindByEmailAsync(email.Trim());
            if (user != null)
            {
                await using var ctx = await dbFactory.CreateDbContextAsync();

                // Anyone can type any address here, so cap what one inbox can be sent. The answer
                // is the same either way, and the link already sent stays valid.
                var hourAgo = DateTime.UtcNow.AddHours(-1);
                var recent = await ctx.PasswordResetRequests
                    .CountAsync(r => r.Email == email.Trim().ToLower() && r.CreatedAt > hourAgo);
                if (recent >= ResetRequestsPerHour)
                    return ServiceResponse.Ok();

                var token = await userManager.GeneratePasswordResetTokenAsync(user);

                var existing = await ctx.PasswordResetRequests
                    .Where(r => r.Email == email.Trim().ToLower()
                             && r.CompletedAt == null && r.DismissedAt == null)
                    .ToListAsync();
                foreach (var old in existing)
                    old.DismissedAt = DateTime.UtcNow;

                var requestId = Guid.NewGuid();
                ctx.PasswordResetRequests.Add(new PasswordResetRequest
                {
                    Id        = requestId,
                    Email     = email.Trim().ToLower(),
                    Token     = token,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddHours(24),
                });
                await ctx.SaveChangesAsync();

                if (!string.IsNullOrWhiteSpace(baseUrl))
                {
                    var link = $"{baseUrl.TrimEnd('/')}/reset-password?id={requestId}";
                    _ = emailSender.SendAsync(
                        email.Trim(),
                        "Reset your ArborKin password",
                        $"""
                    <!DOCTYPE html>
                    <html lang="en">
                    <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
                    <body style="margin:0;padding:0;background:#f0ede8;font-family:Georgia,'Times New Roman',serif;">
                      <table width="100%" cellpadding="0" cellspacing="0" style="background:#f0ede8;padding:40px 16px;">
                        <tr><td align="center">
                          <table width="100%" style="max-width:520px;" cellpadding="0" cellspacing="0">

                            <!-- Header -->
                            <tr>
                              <td style="background:#085041;border-radius:12px 12px 0 0;padding:32px 40px 28px;text-align:center;">
                                <div style="font-family:Georgia,serif;font-size:26px;font-weight:700;color:#ffffff;letter-spacing:0.5px;">
                                  ArborKin
                                </div>
                                <div style="font-size:12px;color:#9FE1CB;letter-spacing:2px;text-transform:uppercase;margin-top:4px;">
                                  Family Tree
                                </div>
                              </td>
                            </tr>

                            <!-- Body -->
                            <tr>
                              <td style="background:#ffffff;padding:40px 40px 32px;">

                                <!-- Lock icon -->
                                <div style="text-align:center;margin-bottom:24px;">
                                  <div style="display:inline-block;background:#E1F5EE;border-radius:50%;width:64px;height:64px;line-height:64px;font-size:28px;text-align:center;">
                                    🔒
                                  </div>
                                </div>

                                <h1 style="margin:0 0 8px;font-family:Georgia,serif;font-size:22px;font-weight:700;color:#1a1a18;text-align:center;">
                                  Password reset request
                                </h1>
                                <p style="margin:0 0 24px;font-size:14px;color:#666662;text-align:center;line-height:1.6;">
                                  We received a request to reset the password on your ArborKin account.
                                  This link expires in <strong style="color:#085041;">24 hours</strong>.
                                </p>

                                <!-- CTA button -->
                                <div style="text-align:center;margin:32px 0;">
                                  <a href="{link}"
                                     style="display:inline-block;background:#085041;color:#ffffff;text-decoration:none;
                                            font-family:Georgia,serif;font-size:15px;font-weight:600;
                                            padding:14px 36px;border-radius:8px;letter-spacing:0.3px;">
                                    Reset my password →
                                  </a>
                                </div>

                                <!-- Link fallback -->
                                <p style="margin:24px 0 0;font-size:12px;color:#999994;text-align:center;line-height:1.6;">
                                  Button not working? Copy and paste this link into your browser:<br>
                                  <a href="{link}" style="color:#0F6E56;word-break:break-all;">{link}</a>
                                </p>
                              </td>
                            </tr>

                            <!-- Security note -->
                            <tr>
                              <td style="background:#f7f5f0;border:1px solid #e8e4dc;border-top:none;padding:20px 40px;">
                                <p style="margin:0;font-size:12px;color:#888884;line-height:1.6;text-align:center;">
                                  🛡️ If you didn't request a password reset, you can safely ignore this email.
                                  Your password will <strong>not</strong> change unless you click the link above.
                                </p>
                              </td>
                            </tr>

                            <!-- Footer -->
                            <tr>
                              <td style="background:#085041;border-radius:0 0 12px 12px;padding:20px 40px;text-align:center;">
                                <p style="margin:0;font-size:11px;color:#9FE1CB;line-height:1.6;">
                                  ArborKin · Family history, beautifully kept
                                </p>
                              </td>
                            </tr>

                          </table>
                        </td></tr>
                      </table>
                    </body>
                    </html>
                    """);
                }
            }
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RequestPasswordResetAsync failed for email {Email}", email);
            return ServiceResponse.Fail("Failed to request password reset.");
        }
    }

    public async Task<ServiceResponse<bool>> IsResetRequestValidAsync(Guid requestId)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var isValid = await ctx.PasswordResetRequests.AnyAsync(r =>
                r.Id == requestId
                && r.CompletedAt == null
                && r.DismissedAt == null
                && r.ExpiresAt > DateTime.UtcNow);
            return ServiceResponse<bool>.Ok(isValid);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "IsResetRequestValidAsync failed for requestId {RequestId}", requestId);
            return ServiceResponse<bool>.Fail("Failed to validate reset request.");
        }
    }

    public async Task<ServiceResponse> ResetPasswordAsync(Guid requestId, string newPassword)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var req = await ctx.PasswordResetRequests.FirstOrDefaultAsync(r =>
                r.Id == requestId
                && r.CompletedAt == null
                && r.DismissedAt == null
                && r.ExpiresAt > DateTime.UtcNow);

            if (req == null)
                return ServiceResponse.Fail("This reset link has expired or is invalid. Please request a new one.");

            var user = await userManager.FindByEmailAsync(req.Email);
            if (user == null)
                return ServiceResponse.Fail("Invalid or expired reset link.");

            var result = await userManager.ResetPasswordAsync(user, req.Token, newPassword);
            if (!result.Succeeded)
                return ServiceResponse.Fail("This reset link has expired or is invalid. Please request a new one.");

            req.CompletedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync();

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ResetPasswordAsync failed for requestId {RequestId}", requestId);
            return ServiceResponse.Fail("Failed to reset password.");
        }
    }

    public async Task<ServiceResponse<List<PasswordResetRequest>>> GetPendingResetRequestsAsync()
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<PasswordResetRequest>>.Fail(SuperUserOnly);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var requests = await ctx.PasswordResetRequests
                .Where(r => r.CompletedAt == null && r.DismissedAt == null && r.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
            return ServiceResponse<List<PasswordResetRequest>>.Ok(requests);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetPendingResetRequestsAsync failed");
            return ServiceResponse<List<PasswordResetRequest>>.Fail("Failed to retrieve reset requests.");
        }
    }

    public async Task<ServiceResponse> DismissResetRequestAsync(Guid id)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse.Fail(SuperUserOnly);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();
            var req = await ctx.PasswordResetRequests.FindAsync(id);
            if (req != null)
            {
                req.DismissedAt = DateTime.UtcNow;
                await ctx.SaveChangesAsync();
            }
            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "DismissResetRequestAsync failed for id {Id}", id);
            return ServiceResponse.Fail("Failed to dismiss reset request.");
        }
    }

    public async Task<ServiceResponse<Guid?>> LinkUserToTreeAsync(
        Guid userId,
        Guid? personId,
        string? firstName,
        string? lastName,
        Guid? connectedPersonId = null,
        string? relationshipType = null)
    {
        try
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return ServiceResponse<Guid?>.Fail("User not found.");

            await using var ctx = await dbFactory.CreateDbContextAsync();

            // Linking stays inside the user's own family (finding S4/S6, docs/security.md):
            // a person from another family behaves as "not found", and a new person is
            // created in the user's family, never the connected person's.
            var userFamilyId = await UserFamilyIdAsync(ctx, userId);
            if (userFamilyId is null)
                return ServiceResponse<Guid?>.Fail("Your account isn't assigned to a family yet.");

            // Your own person is the one you may edit, so an account links itself once. A
            // wrong link is fixed by the super-user (LinkPersonAsync).
            if (user.PersonId.HasValue && user.PersonId != personId)
                return ServiceResponse<Guid?>.Fail("Your account is already linked to someone on the tree.");

            if (personId.HasValue)
            {
                var existingPerson = await ctx.People
                    .FirstOrDefaultAsync(p => p.Id == personId.Value && p.FamilyId == userFamilyId);
                if (existingPerson is null)
                    return ServiceResponse<Guid?>.Fail("Selected person not found.");

                // The link lets the account edit that record, so nobody claims someone who has died.
                if (new FamilyTree.Shared.DTOs.Person.PersonDto { BirthDate = existingPerson.BirthDate, DeathDate = existingPerson.DeathDate, HasDied = existingPerson.HasDied }.IsDeceased)
                    return ServiceResponse<Guid?>.Fail(
                        $"{existingPerson.FirstName} {existingPerson.LastName} is recorded as having died.");

                // IX_AspNetUsers_PersonId is a unique index — one Person can only ever be
                // claimed by one account. Check before writing so a taken person surfaces a
                // clear message instead of a raw DbUpdateException bubbling out of
                // userManager.UpdateAsync (found 2026-07-08: the duplicate-detection modal
                // can legitimately offer an already-claimed person as a "is this you?" match
                // when two different accounts share a name).
                var alreadyLinkedToSomeoneElse = await ctx.Users
                    .AnyAsync(u => u.PersonId == personId.Value && u.Id != userId);
                if (alreadyLinkedToSomeoneElse)
                    return ServiceResponse<Guid?>.Fail(
                        $"{existingPerson.FirstName} {existingPerson.LastName} is already linked to another account.");

                await LinkAccountAsync(ctx, user, personId.Value);
                Audit(ctx, "Update", "User", userId, userId, newValue: JsonSerializer.Serialize(new Dictionary<string, string>
                    { ["Account linked to"] = $"{existingPerson.FirstName} {existingPerson.LastName}".Trim() }));
                await ctx.SaveChangesAsync();
                return ServiceResponse<Guid?>.Ok(personId.Value);
            }

            if (!connectedPersonId.HasValue || string.IsNullOrWhiteSpace(relationshipType))
                return ServiceResponse<Guid?>.Fail("Invalid link parameters.");

            var connectedPerson = await ctx.People
                .FirstOrDefaultAsync(p => p.Id == connectedPersonId.Value && p.FamilyId == userFamilyId);
            if (connectedPerson is null)
                return ServiceResponse<Guid?>.Fail("Connected person not found.");

            if (!IsValidRelationshipToken(relationshipType))
                return ServiceResponse<Guid?>.Fail($"Invalid relationship type: {relationshipType}");
            if (await AlreadyMarriedAsync(ctx, connectedPerson, relationshipType) is { } taken)
                return ServiceResponse<Guid?>.Fail(taken);

            var newPerson = new Person
            {
                Id = Guid.NewGuid(),
                FirstName = firstName?.Trim() ?? "Unknown",
                LastName = lastName?.Trim() ?? "",
                FamilyId = userFamilyId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
            };

            // The person, the link to them and the account are saved together, so a failure
            // can't leave someone on the tree with no link.
            ctx.People.Add(newPerson);

            var (personAId, personBId, finalType) =
                ResolveRelationshipDirection(newPerson.Id, connectedPersonId.Value, relationshipType);

            ctx.Relationships.Add(new Relationship
            {
                Id = Guid.NewGuid(),
                PersonAId = personAId,
                PersonBId = personBId,
                Type = finalType,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
            });
            await LinkAccountAsync(ctx, user, newPerson.Id);
            await SaveNewPersonAsync(ctx, newPerson.Id, userId);
            TellOwnerAdded(newPerson, connectedPerson, relationshipType, "signed up and was added");

            return ServiceResponse<Guid?>.Ok(newPerson.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LinkUserToTreeAsync failed for userId {UserId}", userId);
            return ServiceResponse<Guid?>.Fail("Failed to link user to tree.");
        }
    }

    public async Task<ServiceResponse<HashSet<Guid>>> GetLinkedPersonIdsAsync(IEnumerable<Guid> personIds)
    {
        try
        {
            var ids = personIds.ToList();
            if (ids.Count == 0) return ServiceResponse<HashSet<Guid>>.Ok([]);

            await using var ctx = await dbFactory.CreateDbContextAsync();
            var linked = await ctx.Users
                .Where(u => u.PersonId != null && ids.Contains(u.PersonId.Value))
                .Select(u => u.PersonId!.Value)
                .ToListAsync();
            return ServiceResponse<HashSet<Guid>>.Ok([.. linked]);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetLinkedPersonIdsAsync failed");
            return ServiceResponse<HashSet<Guid>>.Fail("Failed to retrieve linked person IDs.");
        }
    }

    public async Task<ServiceResponse<Guid>> CreateUnlinkedPersonAsync(
        string? firstName,
        string? lastName,
        Guid connectedPersonId,
        string relationshipType,
        Guid createdByUserId)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync();

            // Same rule as LinkUserToTreeAsync: the anchor must be in the creating user's
            // family, so the subject can't be planted in another family's tree.
            var userFamilyId = await UserFamilyIdAsync(ctx, createdByUserId);
            var connectedPerson = userFamilyId is null ? null : await ctx.People
                .FirstOrDefaultAsync(p => p.Id == connectedPersonId && p.FamilyId == userFamilyId);
            if (connectedPerson is null)
                return ServiceResponse<Guid>.Fail("Connected person not found.");

            if (!IsValidRelationshipToken(relationshipType))
                return ServiceResponse<Guid>.Fail($"Invalid relationship type: {relationshipType}");
            if (await AlreadyMarriedAsync(ctx, connectedPerson, relationshipType) is { } taken)
                return ServiceResponse<Guid>.Fail(taken);

            var newPerson = new Person
            {
                Id = Guid.NewGuid(),
                FirstName = firstName?.Trim() ?? "Unknown",
                LastName = lastName?.Trim() ?? "",
                FamilyId = connectedPerson.FamilyId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = createdByUserId,
            };

            ctx.People.Add(newPerson);

            var (personAId, personBId, finalType) =
                ResolveRelationshipDirection(newPerson.Id, connectedPersonId, relationshipType);

            ctx.Relationships.Add(new Relationship
            {
                Id = Guid.NewGuid(),
                PersonAId = personAId,
                PersonBId = personBId,
                Type = finalType,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = createdByUserId,
            });
            await SaveNewPersonAsync(ctx, newPerson.Id, createdByUserId);
            TellOwnerAdded(newPerson, connectedPerson, relationshipType, "was added by someone signing up,");

            return ServiceResponse<Guid>.Ok(newPerson.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CreateUnlinkedPersonAsync failed");
            return ServiceResponse<Guid>.Fail("Failed to create unlinked person.");
        }
    }

    // Changes the account through the caller's context, so it is saved with everything else.
    // The caller saves.
    private static async Task LinkAccountAsync(AppDbContext ctx, AppUser user, Guid personId)
    {
        var account = await ctx.Users.FirstAsync(u => u.Id == user.Id);
        account.PersonId = personId;
        // UserManager keeps its own copy of the account; a later save from it must not undo the link.
        user.PersonId = personId;
        await PlacementService.ResolveForLinkedUserAsync(ctx, user.Id);
    }

    private static async Task SaveNewPersonAsync(AppDbContext ctx, Guid personId, Guid userId)
    {
        var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx);
        Audit(ctx, "Create", "Person", personId, userId, oldValue, newValue);
        await ctx.SaveChangesAsync();
    }

    private static void Audit(AppDbContext ctx, string action, string entityType, Guid entityId, Guid userId,
        string? oldValue = null, string? newValue = null) =>
        ctx.AuditLogs.Add(new AuditLog
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId,
            OldValue = oldValue,
            NewValue = newValue,
            Timestamp = DateTime.UtcNow,
        });

    // One current marriage at a time, as PersonService and RelationshipService keep. Checked before
    // anyone is created. Until 2026-12-24 sign-up skipped it and could give someone a second spouse.
    private static async Task<string?> AlreadyMarriedAsync(AppDbContext ctx, Person connected, string relationshipType)
    {
        if (relationshipType != "Spouse") return null;
        var married = await ctx.Relationships.AnyAsync(r => r.Type == RelationshipType.Spouse && !r.IsEnded && r.EndDate == null &&
            (r.PersonAId == connected.Id || r.PersonBId == connected.Id));
        return married
            ? $"{connected.FirstName} {connected.LastName} is already recorded as married. Choose \"Another relative, or not sure\" and say how you fit in."
            : null;
    }

    // Close family joins the tree without waiting (decided 2026-12-24), so the owner hears about it.
    private void TellOwnerAdded(Person added, Person connected, string relationshipType, string how)
    {
        var link = relationshipType switch
        {
            "ParentOfConnected" => "a parent",
            "ChildOfConnected" => "a child",
            "Spouse" => "the spouse",
            _ => "a sibling",
        };
        _ = OwnerMail.SendAsync(emailSender, config, logger, $"ArborKin: {added.FirstName} {added.LastName} was added to the tree",
            $"{added.FirstName} {added.LastName} {how} as {link} of {connected.FirstName} {connected.LastName}. " +
            "If that's wrong, change it on their edit page.");
    }

    private static Task<Guid?> UserFamilyIdAsync(AppDbContext ctx, Guid userId) =>
        ctx.UserFamilies.Where(uf => uf.UserId == userId)
            .OrderBy(uf => uf.JoinedAt).Select(uf => (Guid?)uf.FamilyId).FirstOrDefaultAsync();

    // "subject" is whichever person was just created (Willa or Bill); "connected" is the
    // existing tree member they're being linked to. Parent direction is explicit in the
    // token because Relationship rows encode PersonAId = parent, PersonBId = child.
    private static bool IsValidRelationshipToken(string token) =>
        token is "ParentOfConnected" or "ChildOfConnected" or "Spouse" or "Sibling";

    private static (Guid PersonAId, Guid PersonBId, RelationshipType Type) ResolveRelationshipDirection(
        Guid subjectId, Guid connectedPersonId, string relationshipType) => relationshipType switch
    {
        "ParentOfConnected" => (subjectId, connectedPersonId, RelationshipType.Parent),
        "ChildOfConnected"  => (connectedPersonId, subjectId, RelationshipType.Parent),
        "Spouse" => subjectId < connectedPersonId
            ? (subjectId, connectedPersonId, RelationshipType.Spouse)
            : (connectedPersonId, subjectId, RelationshipType.Spouse),
        "Sibling" => subjectId < connectedPersonId
            ? (subjectId, connectedPersonId, RelationshipType.Sibling)
            : (connectedPersonId, subjectId, RelationshipType.Sibling),
        _ => throw new ArgumentException($"Invalid relationship type: {relationshipType}")
    };
}
