using FamilyTree.Core.Data;
using FamilyTree.Core.Mappers;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class RelationshipService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<RelationshipService> logger,
    IAuditLogService auditLog,
    ICurrentUserService currentUser) : IRelationshipService
{
    public async Task<ServiceResponse<List<RelationshipDto>>> GetAllAsync(
        CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var familyId = currentUser.FamilyId;
            var isSuperUser = currentUser.IsSuperUser;

            var rels = await ctx.Relationships
                .AsNoTracking()
                .Where(r => isSuperUser ||
                    (familyId.HasValue &&
                     ctx.People.Any(p => p.Id == r.PersonAId && p.FamilyId == familyId) &&
                     ctx.People.Any(p => p.Id == r.PersonBId && p.FamilyId == familyId)))
                .OrderBy(r => r.CreatedAt)
                .Select(r => RelationshipMapper.MapRelationshipToDto(r))
                .ToListAsync(ct);

            return ServiceResponse<List<RelationshipDto>>.Ok(rels);
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse<List<RelationshipDto>>.Fail(
                "Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading all relationships");
            return ServiceResponse<List<RelationshipDto>>.Fail(
                "An error occurred loading relationships.");
        }
    }

    public async Task<ServiceResponse<List<RelationshipDto>>> GetForPersonAsync(
        Guid personId, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var familyId = currentUser.FamilyId;
            var isSuperUser = currentUser.IsSuperUser;

            // Confirm the target person is actually visible to this caller before
            // returning anything about their relationships — otherwise a caller who
            // knows a GUID from another family could enumerate that person's relations.
            var personVisible = await ctx.People.AnyAsync(p => p.Id == personId &&
                (isSuperUser || (familyId.HasValue && p.FamilyId == familyId)), ct);
            if (!personVisible)
                return ServiceResponse<List<RelationshipDto>>.Ok([]);

            // The other party must be visible too, or a legacy cross-family row would hand
            // out a family-B person's ID (finding S3, docs/security.md).
            var visibleIds = ctx.People
                .Where(p => isSuperUser || (familyId.HasValue && p.FamilyId == familyId))
                .Select(p => p.Id);
            var rels = await ctx.Relationships
                .AsNoTracking()
                .Where(r => (r.PersonAId == personId && visibleIds.Contains(r.PersonBId)) ||
                            (r.PersonBId == personId && visibleIds.Contains(r.PersonAId)))
                .OrderBy(r => r.CreatedAt)
                .Select(r => RelationshipMapper.MapRelationshipToDto(r))
                .ToListAsync(ct);

            return ServiceResponse<List<RelationshipDto>>.Ok(rels);
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse<List<RelationshipDto>>.Fail(
                "Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading relationships for person {Id}", personId);
            return ServiceResponse<List<RelationshipDto>>.Fail(
                "An error occurred loading relationships for this person.");
        }
    }

    public async Task<ServiceResponse<RelationshipDto>> CreateAsync(
        RelationshipUpsertDto request, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(request);
            if (!dtoValidation.Success)
                return ServiceResponse<RelationshipDto>.Fail(dtoValidation.Message);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var scopeError = await ValidateBothPeopleInScopeAsync(ctx, request.PersonAId, request.PersonBId, ct);
            if (scopeError != null)
                return ServiceResponse<RelationshipDto>.Fail(scopeError);

            var (a, b) = StoredPair(request);

            // Prevent duplicate relationships of the same type
            var exists = await ctx.Relationships.AnyAsync(
                r => r.PersonAId == a &&
                     r.PersonBId == b &&
                     r.Type == request.Type, ct);

            if (exists)
                return ServiceResponse<RelationshipDto>.Fail(
                    "This relationship already exists.");

            var ruleError = await ValidateNewRelationshipAsync(ctx, request, ct);
            if (ruleError != null)
                return ServiceResponse<RelationshipDto>.Fail(ruleError);

            var loopError = await ValidateNoParentLoopAsync(ctx, request, excludeRelationshipId: null, ct);
            if (loopError != null)
                return ServiceResponse<RelationshipDto>.Fail(loopError);

            var ancestorError = await ValidateAncestorsAsync(ctx, request, excludeRelationshipId: null, ct);
            if (ancestorError != null)
                return ServiceResponse<RelationshipDto>.Fail(ancestorError);

            var userId = currentUser.UserId;
            var relationship = new Relationship
            {
                PersonAId = a,
                PersonBId = b,
                Type = request.Type,
                StartDate = request.StartDate,
                StartDatePrecision = request.StartDate is null ? default : request.StartDatePrecision,
                EndDate = request.EndDate,
                EndDatePrecision = request.EndDate is null ? default : request.EndDatePrecision,
                IsEnded = request.IsEnded || request.EndDate.HasValue,
                Notes = request.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
            };

            ctx.Relationships.Add(relationship);
            var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Create", "Relationship", relationship.Id, oldValue, newValue, userId: userId);

            return ServiceResponse<RelationshipDto>.Ok(RelationshipMapper.MapRelationshipToDto(relationship));
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse<RelationshipDto>.Fail(
                "Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating relationship");
            return ServiceResponse<RelationshipDto>.Fail(
                "An error occurred creating this relationship.");
        }
    }

    public async Task<ServiceResponse<RelationshipDto>> UpdateAsync(
    Guid id,
    RelationshipUpsertDto request,
    CancellationToken ct = default)
    {
        try
        {
            // Admins and Editors can update relationships.
            if (!currentUser.CanEditTree)
                return ServiceResponse<RelationshipDto>.Fail("You do not have permission to update this relationship.");

            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(request);
            if (!dtoValidation.Success)
                return ServiceResponse<RelationshipDto>.Fail(dtoValidation.Message);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var rel = await ctx.Relationships.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (rel is null)
                return ServiceResponse<RelationshipDto>.Fail($"Relationship {id} not found.");

            // Same generic "not found" message whether the relationship truly doesn't
            // exist or exists in a different family — never reveal cross-family
            // existence. Check both the relationship's current people AND the
            // requested new people, so this can't be used to repoint a relationship
            // onto someone from another family either.
            if (await ValidateBothPeopleInScopeAsync(ctx, rel.PersonAId, rel.PersonBId, ct) != null)
                return ServiceResponse<RelationshipDto>.Fail($"Relationship {id} not found.");

            var scopeError = await ValidateBothPeopleInScopeAsync(ctx, request.PersonAId, request.PersonBId, ct);
            if (scopeError != null)
                return ServiceResponse<RelationshipDto>.Fail(scopeError);

            var (a, b) = StoredPair(request);

            // Validate updated relationship
            var ruleError = await ValidateNewRelationshipAsync(ctx, request, ct, excludeRelationshipId: rel.Id);
            if (ruleError != null)
                return ServiceResponse<RelationshipDto>.Fail(ruleError);

            var loopError = await ValidateNoParentLoopAsync(ctx, request, excludeRelationshipId: rel.Id, ct);
            if (loopError != null)
                return ServiceResponse<RelationshipDto>.Fail(loopError);

            var ancestorError = await ValidateAncestorsAsync(ctx, request, excludeRelationshipId: rel.Id, ct);
            if (ancestorError != null)
                return ServiceResponse<RelationshipDto>.Fail(ancestorError);

            // Apply updates
            var userId = currentUser.UserId;
            rel.PersonAId = a;
            rel.PersonBId = b;
            rel.Type = request.Type;
            rel.StartDate = request.StartDate;
            rel.StartDatePrecision = request.StartDate is null ? default : request.StartDatePrecision;
            rel.EndDate = request.EndDate;
            rel.EndDatePrecision = request.EndDate is null ? default : request.EndDatePrecision;
            rel.IsEnded = request.IsEnded || request.EndDate.HasValue;
            rel.Notes = request.Notes?.Trim();
            rel.UpdatedAt = DateTime.UtcNow;
            rel.UpdatedBy = userId;

            var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Update", "Relationship", id, oldValue, newValue, userId: userId);

            return ServiceResponse<RelationshipDto>.Ok(RelationshipMapper.MapRelationshipToDto(rel));
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict updating relationship {Id}", id);
            return ServiceResponse<RelationshipDto>.Fail(
                "This record was modified by someone else. Please reload and try again.");
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse<RelationshipDto>.Fail("Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating relationship {Id}", id);
            return ServiceResponse<RelationshipDto>.Fail(
                "An error occurred updating this relationship.");
        }
    }

    public async Task<ServiceResponse> DeleteAsync(
        Guid id, CancellationToken ct = default)
    {
        try
        {
            // Admins and Editors can delete relationships (decided 2026-12-16).
            if (!currentUser.CanEditTree)
                return ServiceResponse.Fail("You do not have permission to delete this relationship.");

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var relationship = await ctx.Relationships
                .FirstOrDefaultAsync(r => r.Id == id, ct);

            if (relationship is null)
                return ServiceResponse.Fail($"Relationship {id} not found.");

            if (await ValidateBothPeopleInScopeAsync(ctx, relationship.PersonAId, relationship.PersonBId, ct) != null)
                return ServiceResponse.Fail($"Relationship {id} not found.");

            ctx.Relationships.Remove(relationship);
            var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Delete", "Relationship", id, oldValue, newValue, userId: currentUser.UserId);

            return ServiceResponse.Ok();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex,
                "Concurrency conflict deleting relationship {Id}", id);
            return ServiceResponse.Fail(
                "This record was modified by someone else. Please reload and try again.");
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse.Fail("Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting relationship {Id}", id);
            return ServiceResponse.Fail(
                "An error occurred deleting this relationship.");
        }
    }

    // A marriage or sibling link reads the same both ways, so the lower id goes first and it can't be
    // stored twice. A parent link doesn't: PersonA is the parent.
    private static (Guid A, Guid B) StoredPair(RelationshipUpsertDto request) =>
        request.Type is RelationshipType.Spouse or RelationshipType.Sibling
            ? RelationshipMapper.CanonicalPair(request.PersonAId, request.PersonBId)
            : (request.PersonAId, request.PersonBId);

    // Refuses a Parent link that would make someone their own ancestor (R0, docs/TodoList.md):
    // a Parent loop sends the layout engine into unbounded recursion. When updating, the row being
    // replaced is left out of the graph.
    private static async Task<string?> ValidateNoParentLoopAsync(
        AppDbContext ctx, RelationshipUpsertDto request, Guid? excludeRelationshipId, CancellationToken ct)
    {
        if (request.Type != RelationshipType.Parent) return null;

        var graph = new ParentGraph(
            (await ctx.Relationships.AsNoTracking()
                .Where(r => r.Type == RelationshipType.Parent && r.Id != excludeRelationshipId)
                .Select(r => new { r.PersonAId, r.PersonBId })
                .ToListAsync(ct))
            .Select(r => (r.PersonAId, r.PersonBId)));

        var (parent, child) = (request.PersonAId, request.PersonBId);
        if (!graph.WouldCreateLoop(parent, child)) return null;

        var names = await ctx.People.AsNoTracking()
            .Where(p => p.Id == parent || p.Id == child)
            .ToDictionaryAsync(p => p.Id, p => $"{p.FirstName} {p.LastName}", ct);
        return $"{names.GetValueOrDefault(parent, "That person")} can't be recorded as a parent of " +
               $"{names.GetValueOrDefault(child, "that person")}: that would create a loop in the family tree.";
    }

    // The person form's rule that nobody is born on or after a grandchild, or anyone further down,
    // applied to a parent link made on its own. Until 2026-12-24 only the person save ran it.
    private static async Task<string?> ValidateAncestorsAsync(
        AppDbContext ctx, RelationshipUpsertDto request, Guid? excludeRelationshipId, CancellationToken ct)
    {
        if (request.Type != RelationshipType.Parent) return null;

        var childId = request.PersonBId;
        var child = await ctx.People.AsNoTracking().FirstOrDefaultAsync(p => p.Id == childId, ct);
        if (child is null) return null;
        var links = await ctx.Relationships.AsNoTracking()
            .Where(r => r.Type == RelationshipType.Parent && r.Id != excludeRelationshipId &&
                        (r.PersonAId == childId || r.PersonBId == childId))
            .Select(r => new { r.PersonAId, r.PersonBId })
            .ToListAsync(ct);

        return await PersonService.ValidateAncestorDatesAsync(ctx, childId, new PersonUpsertDto
        {
            FirstName = child.FirstName,
            LastName = child.LastName,
            BirthDate = child.BirthDate,
            BirthDatePrecision = child.BirthDatePrecision,
            DeathDate = child.DeathDate,
            DeathDatePrecision = child.DeathDatePrecision,
            Gender = child.Gender,
            ParentIds = [.. links.Where(l => l.PersonBId == childId).Select(l => l.PersonAId), request.PersonAId],
            ChildIds = [.. links.Where(l => l.PersonAId == childId).Select(l => l.PersonBId)],
        }, datesChanged: false, ct);
    }

    // excludeRelationshipId: the row being updated, which must not count as the "other"
    // marriage. Until 2026-10-25 UpdateAsync passed nothing, so an active spouse row always
    // found itself and every edit to it failed with "already in an active marriage".
    private async Task<string?> ValidateNewRelationshipAsync(
        AppDbContext ctx, RelationshipUpsertDto request, CancellationToken ct,
        Guid? excludeRelationshipId = null)
    {
        if (request.PersonAId == request.PersonBId)
            return "A person cannot be related to themselves.";

        // A parent or child can't also be a spouse or sibling (PersonService's
        // ValidateRelativeRolesAsync; B7, 2026-10-25).
        var lineal = request.Type is RelationshipType.Parent or RelationshipType.Adopted;
        var clash = await ctx.Relationships.AnyAsync(r =>
            r.Id != excludeRelationshipId &&
            ((r.PersonAId == request.PersonAId && r.PersonBId == request.PersonBId) ||
             (r.PersonAId == request.PersonBId && r.PersonBId == request.PersonAId)) &&
            (r.Type == RelationshipType.Parent || r.Type == RelationshipType.Adopted) != lineal, ct);
        if (clash)
            return lineal
                ? "These two are already linked as spouses or siblings, so one can't be the other's parent."
                : "One of these two is already the other's parent, so they can't also be spouses or siblings.";

        // Validate date range
        if (request.StartDate.HasValue && request.EndDate.HasValue &&
            request.StartDate.Value >= request.EndDate.Value)
            return "Start date must be before end date.";

        // Impossible dates only (PlausibilityRules errors); the implausible ones are warnings,
        // shown by the person form. Biological links only: an adoptive parent can be any age.
        if (request.Type == RelationshipType.Parent)
        {
            var parent = await ctx.People.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.PersonAId, ct);
            var child = await ctx.People.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.PersonBId, ct);

            if (parent != null && child != null)
            {
                var error = PlausibilityRules.CheckParentChild(PersonService.ToLifeDates(parent), PersonService.ToLifeDates(child))
                    .FirstOrDefault(f => f.Severity == PlausibilitySeverity.Error);
                if (error != null) return error.Message;
            }
        }

        // Only an active marriage conflicts with another active one; recording a past
        // marriage (ended, or with an end date) is fine whatever else the person has.
        if (request.Type == RelationshipType.Spouse && !request.IsEnded && request.EndDate == null)
        {
            var aId = request.PersonAId;
            var bId = request.PersonBId;

            var personA = await ctx.People.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == aId, ct);
            var personB = await ctx.People.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == bId, ct);

            var aHasSpouse = await ctx.Relationships.AnyAsync(
                r => r.Id != excludeRelationshipId &&
                     (r.PersonAId == aId || r.PersonBId == aId) &&
                     r.Type == RelationshipType.Spouse &&
                     !r.IsEnded && r.EndDate == null, ct);
            if (aHasSpouse)
                return $"{personA?.FirstName ?? "This person"} is already in an active marriage.";

            var bHasSpouse = await ctx.Relationships.AnyAsync(
                r => r.Id != excludeRelationshipId &&
                     (r.PersonAId == bId || r.PersonBId == bId) &&
                     r.Type == RelationshipType.Spouse &&
                     !r.IsEnded && r.EndDate == null, ct);
            if (bHasSpouse)
                return $"{personB?.FirstName ?? "This person"} is already in an active marriage.";
        }

        return null;
    }

    // Confirms BOTH people belong to the caller's family (or the caller is a
    // super-user) before allowing a relationship to be created, repointed, updated,
    // or deleted — without this, any authenticated user who knew two GUIDs from
    // different families could link them together, or read/modify a relationship
    // that belongs entirely to someone else's family.
    // Changes one date and nothing else. Saving a person replaces everything it is sent
    // (PersonService.UpdateAsync), so a wedding date carried there would be wiped by any page
    // that forgot it.
    public async Task<ServiceResponse> SetMarriageDateAsync(
        Guid personId, Guid spouseId, KnownDate? married, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            const string notFound = "That marriage was not found in your family.";
            if (await ValidateBothPeopleInScopeAsync(ctx, personId, spouseId, ct) != null)
                return ServiceResponse.Fail(notFound);

            var (a, b) = RelationshipMapper.CanonicalPair(personId, spouseId);
            var rel = await ctx.Relationships.FirstOrDefaultAsync(
                r => r.Type == RelationshipType.Spouse && r.PersonAId == a && r.PersonBId == b, ct);
            if (rel is null) return ServiceResponse.Fail(notFound);

            // Whoever may edit family links; and a Member who has just added the couple, since
            // Members may add people and links.
            var userId = currentUser.UserId;
            if (!currentUser.CanEditTree && (userId is null || rel.CreatedBy != userId))
                return ServiceResponse.Fail("Only an admin can change a wedding date.");

            var people = await ctx.People.AsNoTracking().Where(p => p.Id == a || p.Id == b).ToListAsync(ct);
            var impossible = PlausibilityRules.CheckWedding(
                    people.Select(PersonService.ToLifeDates), married, DateOnly.FromDateTime(DateTime.Today))
                .FirstOrDefault(f => f.Severity == PlausibilitySeverity.Error);
            if (impossible != null) return ServiceResponse.Fail(impossible.Message);

            rel.StartDate = married?.Date;
            rel.StartDatePrecision = married?.Precision ?? default;
            rel.UpdatedAt = DateTime.UtcNow;
            rel.UpdatedBy = userId;

            var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);
            _ = auditLog.LogAsync("Update", "Relationship", rel.Id, oldValue, newValue, userId: userId);
            return ServiceResponse.Ok();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict setting a marriage date");
            return ServiceResponse.Fail("This record was modified by someone else. Please reload and try again.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error setting the date of the marriage of {PersonId} and {SpouseId}", personId, spouseId);
            return ServiceResponse.Fail("An error occurred saving the wedding date.");
        }
    }

    private async Task<string?> ValidateBothPeopleInScopeAsync(
        AppDbContext ctx, Guid personAId, Guid personBId, CancellationToken ct)
    {
        if (currentUser.IsSuperUser) return null;

        var familyId = currentUser.FamilyId;
        if (!familyId.HasValue)
            return "You do not have access to create or modify relationships.";

        var matchingCount = await ctx.People.CountAsync(p =>
            (p.Id == personAId || p.Id == personBId) && p.FamilyId == familyId, ct);

        return matchingCount == 2 ? null : "One or both people were not found in your family.";
    }
}