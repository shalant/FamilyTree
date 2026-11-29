using FamilyTree.Shared;
using FamilyTree.Core.Models;

namespace FamilyTree.Core.Services;

public interface IAdminAuditService
{
    Task<ServiceResponse<List<AuditLog>>> GetAllAuditLogsAsync(int limit = 500, CancellationToken ct = default);

    /// <summary>Names for what audit rows point at, by entity ID. Unnameable IDs are left out.</summary>
    Task<ServiceResponse<Dictionary<Guid, string>>> GetSubjectNamesAsync(IReadOnlyCollection<AuditLog> logs, CancellationToken ct = default);
}
