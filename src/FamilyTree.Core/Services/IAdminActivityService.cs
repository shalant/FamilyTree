using FamilyTree.Shared;
using FamilyTree.Core.Models;

namespace FamilyTree.Core.Services;

public interface IAdminActivityService
{
    /// <summary>Actions per user per day, where a day is a day in <paramref name="zone"/>. Newest first.</summary>
    Task<ServiceResponse<List<UserActivity>>> GetRecentActivityAsync(TimeZoneInfo zone, int limit = 200, CancellationToken ct = default);

    Task<ServiceResponse<List<AuditLog>>> GetActivityAuditLogsAsync(Guid? userId, DateOnly date, TimeZoneInfo zone, CancellationToken ct = default);
}
