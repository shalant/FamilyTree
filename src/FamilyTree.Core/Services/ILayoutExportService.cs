using FamilyTree.Shared;

namespace FamilyTree.Core.Services;

public interface ILayoutExportService
{
    /// <summary>
    /// Super-user only, read-only: the caller's own family as a layout test fixture, the same
    /// JSON scripts/export-layout-fixture.sql writes, with focus and anchor already set to
    /// the caller. Holds real names and birth dates, so it belongs only in the gitignored
    /// LayoutQuality/Fixtures/private folder.
    /// </summary>
    Task<ServiceResponse<string>> ExportAsync(CancellationToken ct = default);
}
