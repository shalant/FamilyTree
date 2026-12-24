namespace FamilyTree.Core.Services;

public interface IUserDeviceService
{
    // Notes that this account opened the app with this browser, and from which address. Does
    // nothing for an unknown account or a User-Agent that names no device. Returns the row's id
    // when its address is new and still needs a town (LocateAsync).
    Task<Guid?> RecordAsync(Guid userId, string? userAgent, string? ipAddress = null, CancellationToken ct = default);

    // Looks up the town for a row's address. Separate so a page load never waits for it.
    Task LocateAsync(Guid deviceId, CancellationToken ct = default);
}

public interface IIpLocator
{
    // "City, Region, Country", or null when the address has no answer.
    Task<string?> LocateAsync(string ipAddress, CancellationToken ct = default);
}
