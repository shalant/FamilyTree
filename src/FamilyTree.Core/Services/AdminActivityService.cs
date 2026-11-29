using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class AdminActivityService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<AdminActivityService> logger,
    ICurrentUserService currentUser) : IAdminActivityService
{
    // Activity and audit rows carry no FamilyId and span every family, the same data the
    // Audit log tab shows. SuperUser-only (finding S2, docs/security.md, 2026-10-10).
    private const string Denied = "Only the site owner can view activity.";

    public async Task<ServiceResponse<List<UserActivity>>> GetRecentActivityAsync(TimeZoneInfo zone, int limit = 200, CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<UserActivity>>.Fail(Denied);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            // Counted from the audit rows, not UserActivities: that table is bucketed by UTC day,
            // which put a Central evening under the next day (2026-11-28).
            var rows = await ctx.AuditLogs
                .AsNoTracking()
                .Where(a => a.UserId != null)
                .Select(a => new { a.UserId, a.Timestamp })
                .ToListAsync(ct);

            var activity = rows
                .GroupBy(a => (a.UserId, Date: DayIn(a.Timestamp, zone)))
                .OrderByDescending(g => g.Key.Date)
                .ThenByDescending(g => g.Max(a => a.Timestamp))
                .Take(limit)
                .Select(g => new UserActivity { UserId = g.Key.UserId, Date = g.Key.Date, ActionCount = g.Count() })
                .ToList();

            return ServiceResponse<List<UserActivity>>.Ok(activity);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading user activity");
            return ServiceResponse<List<UserActivity>>.Fail("Failed to load activity data.");
        }
    }

    public async Task<ServiceResponse<List<AuditLog>>> GetActivityAuditLogsAsync(Guid? userId, DateOnly date, TimeZoneInfo zone, CancellationToken ct = default)
    {
        if (!currentUser.IsSuperUser) return ServiceResponse<List<AuditLog>>.Fail(Denied);

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            // No zone is more than a day from UTC: fetch that window, then keep the viewer's day.
            var from = date.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var to = date.AddDays(2).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var window = await ctx.AuditLogs
                .AsNoTracking()
                .Where(a => a.UserId == userId && a.Timestamp >= from && a.Timestamp < to)
                .OrderByDescending(a => a.Timestamp)
                .ToListAsync(ct);
            var logs = window.Where(a => DayIn(a.Timestamp, zone) == date).ToList();

            return ServiceResponse<List<AuditLog>>.Ok(logs);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading activity audit logs for user {UserId}", userId);
            return ServiceResponse<List<AuditLog>>.Fail("Failed to load audit logs.");
        }
    }

    private static DateOnly DayIn(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));
}
