namespace FamilyTree.Core.Services;

public interface IUserDeviceService
{
    // Notes that this account opened the app with this browser. Does nothing for an unknown
    // account or a User-Agent that names no device.
    Task RecordAsync(Guid userId, string? userAgent, CancellationToken ct = default);
}
