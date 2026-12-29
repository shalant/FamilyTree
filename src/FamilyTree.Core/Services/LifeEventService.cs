using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

/// <summary>
/// Life events (2026-12-24). Permissions follow photos (decided 2026-12-24): any family member may
/// add one and change or delete their own; an Editor or Admin may change any.
/// </summary>
public class LifeEventService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<LifeEventService> logger,
    IAuditLogService auditLog,
    ICurrentUserService currentUser) : ILifeEventService
{
    private const string NotFound = "That event was not found in your family.";

    private IQueryable<LifeEvent> Visible(AppDbContext ctx)
    {
        var familyId = currentUser.FamilyId;
        var isSuperUser = currentUser.IsSuperUser;
        // An event whose people are all deleted is hidden, and returns with any of them.
        return ctx.LifeEvents.Where(e => (isSuperUser || (familyId.HasValue && e.FamilyId == familyId)) && e.People.Any());
    }

    private bool CanChange(LifeEvent e) =>
        currentUser.CanEditTree || (currentUser.UserId.HasValue && e.CreatedBy == currentUser.UserId);

    public Task<ServiceResponse<List<LifeEventDto>>> GetForPersonAsync(Guid personId, CancellationToken ct = default) =>
        LoadAsync(q => q.Where(e => e.People.Any(t => t.PersonId == personId)), ct);

    public Task<ServiceResponse<List<LifeEventDto>>> GetAnniversariesAsync(CancellationToken ct = default) =>
        LoadAsync(q => q.Where(e => (e.Type == LifeEventType.Graduation || e.Type == LifeEventType.BarBatMitzvah)
                                    && e.Date != null && e.DatePrecision == DatePrecision.Day), ct);

    private async Task<ServiceResponse<List<LifeEventDto>>> LoadAsync(
        Func<IQueryable<LifeEvent>, IQueryable<LifeEvent>> narrow, CancellationToken ct)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var events = await narrow(Visible(ctx)).AsNoTracking().Include(e => e.People)
                .OrderBy(e => e.Date).ThenBy(e => e.CreatedAt).ToListAsync(ct);
            return ServiceResponse<List<LifeEventDto>>.Ok([.. events.Select(Map)]);
        }
        catch (OperationCanceledException)
        {
            return ServiceResponse<List<LifeEventDto>>.Fail("Request was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading life events");
            return ServiceResponse<List<LifeEventDto>>.Fail("An error occurred loading life events.");
        }
    }

    public async Task<ServiceResponse<LifeEventDto>> CreateAsync(LifeEventUpsertDto dto, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var (people, familyId, refused) = await CheckAsync(ctx, dto, null, ct);
            if (refused != null) return ServiceResponse<LifeEventDto>.Fail(refused);

            var e = new LifeEvent
            {
                Id = Guid.NewGuid(), FamilyId = familyId, CreatedAt = DateTime.UtcNow, CreatedBy = currentUser.UserId,
                People = [.. people.Select(id => new LifeEventPerson { PersonId = id })],
            };
            Apply(e, dto);
            ctx.LifeEvents.Add(e);
            return await SaveAsync(ctx, e, "Create", ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error adding a life event");
            return ServiceResponse<LifeEventDto>.Fail("An error occurred saving this event.");
        }
    }

    public async Task<ServiceResponse<LifeEventDto>> UpdateAsync(Guid id, LifeEventUpsertDto dto, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            // Someone deleted isn't loaded (query filter), so their place in it is left alone.
            var e = await Visible(ctx).Include(x => x.People).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return ServiceResponse<LifeEventDto>.Fail(NotFound);
            if (!CanChange(e))
                return ServiceResponse<LifeEventDto>.Fail("Only the person who added this, or an admin, can change it.");

            var (people, _, refused) = await CheckAsync(ctx, dto, e.FamilyId, ct);
            if (refused != null) return ServiceResponse<LifeEventDto>.Fail(refused);

            Apply(e, dto);
            e.UpdatedAt = DateTime.UtcNow;
            e.UpdatedBy = currentUser.UserId;
            foreach (var gone in e.People.Where(t => !people.Contains(t.PersonId)).ToList()) e.People.Remove(gone);
            foreach (var added in people.Where(p => e.People.All(t => t.PersonId != p)).ToList())
                e.People.Add(new LifeEventPerson { LifeEventId = id, PersonId = added });
            return await SaveAsync(ctx, e, "Update", ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict updating life event {Id}", id);
            return ServiceResponse<LifeEventDto>.Fail("This record was modified by someone else. Please reload and try again.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating life event {Id}", id);
            return ServiceResponse<LifeEventDto>.Fail("An error occurred saving this event.");
        }
    }

    public async Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var e = await Visible(ctx).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return ServiceResponse.Fail(NotFound);
            if (!CanChange(e)) return ServiceResponse.Fail("Only the person who added this, or an admin, can delete it.");

            e.DeletedAt = DateTime.UtcNow;
            e.DeletedBy = currentUser.UserId;
            var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);
            _ = auditLog.LogAsync("Delete", "LifeEvent", id, oldValue, newValue, userId: currentUser.UserId);
            return ServiceResponse.Ok();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict deleting life event {Id}", id);
            return ServiceResponse.Fail("This record was modified by someone else. Please reload and try again.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting life event {Id}", id);
            return ServiceResponse.Fail("An error occurred deleting this event.");
        }
    }

    private async Task<ServiceResponse<LifeEventDto>> SaveAsync(AppDbContext ctx, LifeEvent e, string action, CancellationToken ct)
    {
        var (oldValue, newValue) = await AuditChanges.CaptureAsync(ctx, ct);
        await ctx.SaveChangesAsync(ct);
        _ = auditLog.LogAsync(action, "LifeEvent", e.Id, oldValue, newValue, userId: currentUser.UserId);
        return ServiceResponse<LifeEventDto>.Ok(Map(e));
    }

    // Everyone named must be on one family's tree: the event's own when there is one, otherwise the
    // family of the first person, which also places an event the super-user adds.
    private async Task<(List<Guid> People, Guid FamilyId, string? Refused)> CheckAsync(
        AppDbContext ctx, LifeEventUpsertDto dto, Guid? eventFamily, CancellationToken ct)
    {
        var ids = dto.PersonIds.Distinct().ToList();
        if (ids.Count == 0) return (ids, default, "Choose who this happened to.");
        if (!Enum.IsDefined(dto.Type)) return (ids, default, "Choose what kind of event this is.");
        if (dto.Type == LifeEventType.Other && string.IsNullOrWhiteSpace(dto.Title)) return (ids, default, "Say what happened.");
        if (dto.Title?.Trim().Length > 200) return (ids, default, "The title is too long (200 characters at most).");
        if (dto.Place?.Trim().Length > 200) return (ids, default, "The place is too long (200 characters at most).");
        if (dto.Notes?.Trim().Length > 2000) return (ids, default, "The notes are too long (2,000 characters at most).");

        var callerFamily = currentUser.FamilyId;
        var isSuperUser = currentUser.IsSuperUser;
        var people = await ctx.People.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && (isSuperUser || (callerFamily.HasValue && p.FamilyId == callerFamily)))
            .ToListAsync(ct);
        var family = eventFamily ?? people.FirstOrDefault(p => p.Id == ids[0])?.FamilyId;
        if (family is not { } familyId || people.Count != ids.Count || people.Any(p => p.FamilyId != familyId))
            return (ids, default, "Someone in this event wasn't found on this family's tree.");

        var impossible = PlausibilityRules.CheckLifeEvent(
                people.Select(PersonService.ToLifeDates), dto.When, dto.Until, DateOnly.FromDateTime(DateTime.Today))
            .FirstOrDefault(f => f.Severity == PlausibilitySeverity.Error);
        return (ids, familyId, impossible?.Message);
    }

    private static void Apply(LifeEvent e, LifeEventUpsertDto dto)
    {
        static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        e.Type = dto.Type;
        e.Title = Clean(dto.Title);
        e.Date = dto.When?.Date;
        e.DatePrecision = dto.When?.Precision ?? default;
        e.EndDate = dto.Until?.Date;
        e.EndDatePrecision = dto.Until?.Precision ?? default;
        e.Place = Clean(dto.Place);
        e.Notes = Clean(dto.Notes);
    }

    private LifeEventDto Map(LifeEvent e) => new()
    {
        Id = e.Id, Type = e.Type, Title = e.Title, Place = e.Place, Notes = e.Notes,
        When = KnownDate.Of(e.Date, e.DatePrecision),
        Until = KnownDate.Of(e.EndDate, e.EndDatePrecision),
        PersonIds = [.. e.People.Select(t => t.PersonId)],
        CanChange = CanChange(e),
    };
}
