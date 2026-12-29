using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class StoryService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<StoryService> logger,
    IAuditLogService auditLog,
    ICurrentUserService currentUser) : IStoryService
{
    // ─────────────────────────────────────────────────────────────
    //  FAMILY SCOPE (findings S3/S4, docs/security.md, 2026-10-10)
    // ─────────────────────────────────────────────────────────────
    // A story has no FamilyId column. It belongs to its subject's family when linked;
    // an unlinked one (PersonId == null) belongs to its author's family, or for an
    // invite response, to the family of whoever sent the invite.
    private IQueryable<Story> ScopedStories(AppDbContext ctx)
    {
        if (currentUser.IsSuperUser) return ctx.Stories;
        if (currentUser.FamilyId is not { } familyId) return ctx.Stories.Where(_ => false);

        return ctx.Stories.Where(s =>
            (s.PersonId != null && ctx.People.Any(p => p.Id == s.PersonId && p.FamilyId == familyId)) ||
            (s.PersonId == null &&
                ((s.AuthorId != null && ctx.UserFamilies.Any(uf => uf.UserId == s.AuthorId && uf.FamilyId == familyId)) ||
                 (s.InviteId != null && ctx.StoryInvites.Any(i => i.Id == s.InviteId &&
                     ctx.UserFamilies.Any(uf => uf.UserId == i.InvitedByUserId && uf.FamilyId == familyId))))));
    }

    private IQueryable<Person> ScopedPeople(AppDbContext ctx)
    {
        var familyId = currentUser.FamilyId;
        var isSuperUser = currentUser.IsSuperUser;
        return ctx.People.Where(p => isSuperUser || (familyId.HasValue && p.FamilyId == familyId));
    }

    private bool IsAdmin => currentUser.IsSuperUser || currentUser.IsAdmin;

    // The family a story belongs to, by the same rule as ScopedStories; null when it
    // can't be determined (e.g. an unlinked story written by a super-user).
    private static async Task<Guid?> StoryFamilyIdAsync(AppDbContext ctx, Story story, CancellationToken ct)
    {
        if (story.PersonId is { } personId)
            return await ctx.People.IgnoreQueryFilters().Where(p => p.Id == personId)
                .Select(p => p.FamilyId).FirstOrDefaultAsync(ct);

        var userId = story.AuthorId
            ?? await ctx.StoryInvites.Where(i => i.Id == story.InviteId)
                .Select(i => (Guid?)i.InvitedByUserId).FirstOrDefaultAsync(ct);
        if (userId is null) return null;

        return await ctx.UserFamilies.Where(uf => uf.UserId == userId)
            .OrderBy(uf => uf.JoinedAt).Select(uf => (Guid?)uf.FamilyId).FirstOrDefaultAsync(ct);
    }

    // Whether the story can be about this person: someone the caller can see, in the story's own family,
    // so a story can't be moved into, or attached to, another family (finding S4).
    private async Task<bool> CanBeAboutAsync(
        AppDbContext ctx, Story story, Guid personId, IQueryable<Person> people, CancellationToken ct)
    {
        var familyId = await StoryFamilyIdAsync(ctx, story, ct);
        return await people.AnyAsync(p => p.Id == personId &&
            (familyId == null ? currentUser.IsSuperUser : p.FamilyId == familyId), ct);
    }

    // Who else may be named in a story about ownerId: living entries of the same family. For the
    // super-user too, whose own scope is every family.
    private async Task<(List<Guid> Ids, string? Refused)> CheckAlsoAboutAsync(
        AppDbContext ctx, Guid? ownerId, List<Guid>? wanted, CancellationToken ct)
    {
        var ids = (wanted ?? []).Where(id => id != ownerId).Distinct().ToList();
        if (ids.Count == 0) return (ids, null);
        if (ownerId is null)
            return (ids, "Choose who the story is about before adding anyone else.");

        var familyId = await ScopedPeople(ctx).Where(p => p.Id == ownerId).Select(p => p.FamilyId).FirstOrDefaultAsync(ct);
        var found = await ScopedPeople(ctx).CountAsync(p => ids.Contains(p.Id) && p.FamilyId == familyId, ct);
        return (ids, found == ids.Count ? null : "Someone you added wasn't found on this family's tree.");
    }

    // ─────────────────────────────────────────────────────────────
    //  GET BY PERSON
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<StoryDto>>> GetByPersonAsync(
        Guid personId, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Approved and not hidden only: the person drawer showed pending invite
            // responses and admin-hidden stories to every member, bypassing moderation.
            // Admins review those in Admin > Stories.
            var stories = await ScopedStories(ctx)
                .AsNoTracking()
                .Include(s => s.Author)
                .Include(s => s.AlsoAbout)
                .Where(s => (s.PersonId == personId || s.AlsoAbout.Any(t => t.PersonId == personId))
                    && s.IsApproved && !s.IsHidden)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            return ServiceResponse<List<StoryDto>>.Ok(stories.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading stories for person {PersonId}", personId);
            return ServiceResponse<List<StoryDto>>.Fail(
                "An error occurred loading stories for this person.");
        }
    }

    // Same rule as GetByPersonAsync, so a mark never leads to an empty list.
    public async Task<ServiceResponse<List<Guid>>> GetPersonIdsWithStoriesAsync(CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var shown = ScopedStories(ctx).Where(s => s.IsApproved && !s.IsHidden);
            var about = await shown.Where(s => s.PersonId != null).Select(s => s.PersonId!.Value).ToListAsync(ct);
            var alsoAbout = await shown.SelectMany(s => s.AlsoAbout).Select(t => t.PersonId).ToListAsync(ct);
            return ServiceResponse<List<Guid>>.Ok(about.Union(alsoAbout).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading which people have stories");
            return ServiceResponse<List<Guid>>.Fail("An error occurred loading stories.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  CREATE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> CreateAsync(
        StoryUpsertDto dto, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse<StoryDto>.Fail(dtoValidation.Message);

            if (dto.PersonId is null && string.IsNullOrWhiteSpace(dto.UnlinkedPersonName))
                return ServiceResponse<StoryDto>.Fail(
                    "Either an existing person or a person's name is required.");

            // Stories are published immediately (IsApproved = true), so an anonymous or
            // family-less caller must not reach this (finding S1).
            if (currentUser.UserId is null || (!currentUser.IsSuperUser && !currentUser.FamilyId.HasValue))
                return ServiceResponse<StoryDto>.Fail("You must be signed in to a family to add a story.");

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            if (dto.PersonId.HasValue)
            {
                var personExists = await ScopedPeople(ctx).AnyAsync(p => p.Id == dto.PersonId, ct);
                if (!personExists)
                    return ServiceResponse<StoryDto>.Fail($"Person {dto.PersonId} not found.");
            }

            var (alsoAbout, refused) = await CheckAlsoAboutAsync(ctx, dto.PersonId, dto.AlsoAboutIds, ct);
            if (refused is not null)
                return ServiceResponse<StoryDto>.Fail(refused);

            var userId = currentUser.UserId;
            var story = new Story
            {
                Id = Guid.NewGuid(),
                PersonId = dto.PersonId,
                UnlinkedPersonName = dto.PersonId.HasValue ? null : dto.UnlinkedPersonName,
                AuthorId = userId,
                Title = dto.Title,
                Body = dto.Body,
                EventId = dto.EventId,
                IsApproved = true,
                CreatedAt = DateTime.UtcNow,
                AlsoAbout = alsoAbout.Select(id => new StoryPerson { PersonId = id }).ToList(),
            };

            ctx.Stories.Add(story);
            await ctx.SaveChangesAsync(ct);
            await ctx.Entry(story).Reference(s => s.Author).LoadAsync(ct);

            _ = auditLog.LogAsync("Create", "Story", story.Id, userId: userId);

            return ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating story");
            return ServiceResponse<StoryDto>.Fail(
                "An error occurred creating this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  UPDATE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> UpdateAsync(
        Guid id, StoryUpsertDto dto, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse<StoryDto>.Fail(dtoValidation.Message);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Unlinked stories used to be in scope for every caller (!s.PersonId.HasValue).
            // Now: in the caller's family, and the caller is its author or an Admin.
            var story = await ScopedStories(ctx).Include(s => s.AlsoAbout).FirstOrDefaultAsync(s => s.Id == id, ct);
            if (story is null)
                return ServiceResponse<StoryDto>.Fail($"Story {id} not found.");
            if (!IsAdmin && story.AuthorId != currentUser.UserId)
                return ServiceResponse<StoryDto>.Fail("You can only edit stories you wrote.");

            // A story about a typed name can be put on someone here, in the same save as its tags.
            // One already about someone keeps them, whatever is sent.
            if (story.PersonId is null && dto.PersonId is { } about)
            {
                if (!await CanBeAboutAsync(ctx, story, about, ScopedPeople(ctx), ct))
                    return ServiceResponse<StoryDto>.Fail("The person you chose wasn't found on this family's tree.");
                story.PersonId = about;
                story.UnlinkedPersonName = null;
            }

            if (dto.AlsoAboutIds is not null)
            {
                var (alsoAbout, refused) = await CheckAlsoAboutAsync(ctx, story.PersonId, dto.AlsoAboutIds, ct);
                if (refused is not null)
                    return ServiceResponse<StoryDto>.Fail(refused);

                story.AlsoAbout.RemoveAll(t => !alsoAbout.Contains(t.PersonId));
                story.AlsoAbout.AddRange(alsoAbout
                    .Where(pid => story.AlsoAbout.All(t => t.PersonId != pid))
                    .Select(pid => new StoryPerson { StoryId = story.Id, PersonId = pid }));
            }

            story.Title = dto.Title;
            story.Body = dto.Body;
            story.EventId = dto.EventId;
            story.UpdatedAt = DateTime.UtcNow;

            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Update", "Story", id, userId: currentUser.UserId);

            return ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating story {Id}", id);
            return ServiceResponse<StoryDto>.Fail(
                "An error occurred updating this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  DELETE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var story = await ScopedStories(ctx).FirstOrDefaultAsync(s => s.Id == id, ct);
            if (story is null)
                return ServiceResponse.Fail($"Story {id} not found.");
            if (!IsAdmin && story.AuthorId != currentUser.UserId)
                return ServiceResponse.Fail("You can only delete stories you wrote.");

            ctx.Stories.Remove(story);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Delete", "Story", id, userId: currentUser.UserId);

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting story {Id}", id);
            return ServiceResponse.Fail(
                "An error occurred deleting this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET ALL APPROVED (public feed — excludes hidden)
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<StoryDto>>> GetAllApprovedAsync(CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var stories = await ScopedStories(ctx)
                .AsNoTracking()
                .Include(s => s.Author)
                .Include(s => s.AlsoAbout)
                .Where(s => s.IsApproved && !s.IsHidden)
                .OrderBy(s => s.SortOrder)
                .ThenByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            return ServiceResponse<List<StoryDto>>.Ok(stories.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading all approved stories");
            return ServiceResponse<List<StoryDto>>.Fail(
                "An error occurred loading stories.");
        }
    }

    // The same answer for a story that is hidden, waiting, another family's or gone.
    public async Task<ServiceResponse<StoryDto>> GetApprovedAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var story = await ScopedStories(ctx)
                .AsNoTracking()
                .Include(s => s.Author)
                .Include(s => s.AlsoAbout)
                .FirstOrDefaultAsync(s => s.Id == id && s.IsApproved && !s.IsHidden, ct);

            return story is null
                ? ServiceResponse<StoryDto>.Fail("That story isn't here any more.")
                : ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading story {Id}", id);
            return ServiceResponse<StoryDto>.Fail("An error occurred loading this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET ALL (admin management — every status)
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<StoryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        if (!IsAdmin) return ServiceResponse<List<StoryDto>>.Fail("Only admins can manage stories.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var stories = await ScopedStories(ctx)
                .AsNoTracking()
                .Include(s => s.Author)
                .Include(s => s.Person)
                .Include(s => s.AlsoAbout)
                .OrderBy(s => s.SortOrder)
                .ThenByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            return ServiceResponse<List<StoryDto>>.Ok(stories.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading all stories");
            return ServiceResponse<List<StoryDto>>.Fail(
                "An error occurred loading stories.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  SET HIDDEN
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> SetHiddenAsync(
        Guid storyId, bool hidden, CancellationToken ct = default)
    {
        if (!IsAdmin) return ServiceResponse<StoryDto>.Fail("Only admins can manage stories.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var story = await ScopedStories(ctx).Include(s => s.AlsoAbout).FirstOrDefaultAsync(s => s.Id == storyId, ct);
            if (story is null)
                return ServiceResponse<StoryDto>.Fail($"Story {storyId} not found.");

            story.IsHidden = hidden;
            story.UpdatedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync(hidden ? "Hide" : "Unhide", "Story", storyId, userId: currentUser.UserId);

            return ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error setting hidden state for story {Id}", storyId);
            return ServiceResponse<StoryDto>.Fail(
                "An error occurred updating this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  MOVE (reorder relative to display order, -1 = up, +1 = down)
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse> MoveAsync(Guid storyId, int direction, CancellationToken ct = default)
    {
        if (!IsAdmin) return ServiceResponse.Fail("Only admins can manage stories.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Reorders within the caller's family only; the global list used to swap
            // SortOrder with whichever family's story happened to sit next to it.
            var ordered = await ScopedStories(ctx)
                .OrderBy(s => s.SortOrder)
                .ThenByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            var index = ordered.FindIndex(s => s.Id == storyId);
            if (index < 0)
                return ServiceResponse.Fail($"Story {storyId} not found.");

            var swapIndex = index + direction;
            if (swapIndex < 0 || swapIndex >= ordered.Count)
                return ServiceResponse.Ok();

            (ordered[index].SortOrder, ordered[swapIndex].SortOrder) =
                (ordered[swapIndex].SortOrder, ordered[index].SortOrder);

            await ctx.SaveChangesAsync(ct);

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reordering story {Id}", storyId);
            return ServiceResponse.Fail("An error occurred reordering this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET UNLINKED
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<StoryDto>>> GetUnlinkedAsync(CancellationToken ct = default)
    {
        if (!IsAdmin) return ServiceResponse<List<StoryDto>>.Fail("Only admins can manage stories.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var stories = await ScopedStories(ctx)
                .AsNoTracking()
                .Include(s => s.Author)
                .Where(s => s.PersonId == null)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            return ServiceResponse<List<StoryDto>>.Ok(stories.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading unlinked stories");
            return ServiceResponse<List<StoryDto>>.Fail(
                "An error occurred loading unlinked stories.");
        }
    }

    public async Task<ServiceResponse<List<StoryDto>>> GetByAuthorEmailAsync(string email, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var normalized = email.Trim().ToLower();
            var stories = await ctx.Stories
                .AsNoTracking()
                .Include(s => s.Author)
                .Include(s => s.Invite)
                .Where(s => (s.Author != null && s.Author.Email != null && s.Author.Email.ToLower() == normalized)
                         || (s.Invite != null && s.Invite.InvitedEmail.ToLower() == normalized))
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync(ct);

            return ServiceResponse<List<StoryDto>>.Ok(stories.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading stories by author email");
            return ServiceResponse<List<StoryDto>>.Fail(
                "An error occurred loading stories.");
        }
    }

    public async Task<ServiceResponse<StoryDto?>> GetPendingLinkingSubjectAsync(string email, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var normalized = email.Trim().ToLower();

            // Deliberately AuthorId == null (never a self-authored story) — someone
            // writing about themselves under a free-text name must never drive the
            // "subject-first" flow, or the modal ends up asking "is Tom related to
            // anyone?" about Tom while Tom is the one answering.
            var story = await ctx.Stories
                .AsNoTracking()
                .Include(s => s.Invite)
                .Where(s => s.PersonId == null
                         && s.AuthorId == null
                         && !string.IsNullOrWhiteSpace(s.UnlinkedPersonName)
                         && s.Invite != null
                         && s.Invite.InvitedEmail.ToLower() == normalized)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync(ct);

            return ServiceResponse<StoryDto?>.Ok(story is null ? null : MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading pending linking subject for email");
            return ServiceResponse<StoryDto?>.Fail("An error occurred loading the pending story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  LINK TO PERSON
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> LinkToPersonAsync(
        Guid storyId, Guid personId, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Two callers: Admin > Stories (an Admin linking any story in their family) and
            // the post-signup LinkToTreeModal, which runs before the new user is signed in.
            var story = IsAdmin
                ? await ScopedStories(ctx).Include(s => s.AlsoAbout).FirstOrDefaultAsync(s => s.Id == storyId, ct)
                : await ctx.Stories.FirstOrDefaultAsync(s => s.Id == storyId && s.PersonId == null, ct);
            if (story is null)
                return ServiceResponse<StoryDto>.Fail($"Story {storyId} not found.");

            if (!await CanBeAboutAsync(ctx, story, personId, IsAdmin ? ScopedPeople(ctx) : ctx.People, ct))
                return ServiceResponse<StoryDto>.Fail($"Person {personId} not found.");

            story.PersonId = personId;
            story.UnlinkedPersonName = null;
            story.UpdatedAt = DateTime.UtcNow;

            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Link", "Story", storyId, userId: currentUser.UserId);

            return ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error linking story {Id} to person {PersonId}", storyId, personId);
            return ServiceResponse<StoryDto>.Fail(
                "An error occurred linking this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  APPROVE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<StoryDto>> ApproveAsync(Guid storyId, CancellationToken ct = default)
    {
        if (!IsAdmin) return ServiceResponse<StoryDto>.Fail("Only admins can manage stories.");

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var story = await ScopedStories(ctx).Include(s => s.AlsoAbout).FirstOrDefaultAsync(s => s.Id == storyId, ct);
            if (story is null)
                return ServiceResponse<StoryDto>.Fail($"Story {storyId} not found.");

            story.IsApproved = true;
            story.UpdatedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Approve", "Story", storyId, userId: currentUser.UserId);

            return ServiceResponse<StoryDto>.Ok(MapToDto(story));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error approving story {Id}", storyId);
            return ServiceResponse<StoryDto>.Fail(
                "An error occurred approving this story.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  MAPPING
    // ─────────────────────────────────────────────────────────────
    private static StoryDto MapToDto(Story story) => new()
    {
        Id = story.Id,
        PersonId = story.PersonId,
        AlsoAboutIds = story.AlsoAbout.Select(t => t.PersonId).ToList(),
        UnlinkedPersonName = story.UnlinkedPersonName,
        AuthorId = story.AuthorId,
        AuthorDisplayName = story.Author?.DisplayName,
        AuthorName = story.AuthorName,
        InviteId = story.InviteId,
        Title = story.Title,
        Body = story.Body,
        CreatedAt = story.CreatedAt,
        UpdatedAt = story.UpdatedAt,
        EventId = story.EventId,
        IsApproved = story.IsApproved,
        IsHidden = story.IsHidden,
        SortOrder = story.SortOrder,
    };
}
