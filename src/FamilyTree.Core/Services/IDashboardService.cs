using FamilyTree.Shared.DTOs.Dashboard;

namespace FamilyTree.Core.Services;

public interface IDashboardService
{
    /// <param name="zone">The viewer's time zone, which decides what counts as "today". UTC if null.</param>
    Task<DashboardStatsDto> GetDashboardStatsAsync(TimeZoneInfo? zone = null);
}
