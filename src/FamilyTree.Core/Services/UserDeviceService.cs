using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class UserDeviceService(
    IDbContextFactory<AppDbContext> dbFactory,
    IIpLocator locator,
    ILogger<UserDeviceService> logger) : IUserDeviceService
{
    // Page loads come in bunches; an hour is fine enough for "when did they last use it".
    internal static readonly TimeSpan Refresh = TimeSpan.FromHours(1);

    public async Task<Guid?> RecordAsync(Guid userId, string? userAgent, string? ipAddress = null, CancellationToken ct = default)
    {
        var device = DeviceName.From(userAgent);
        if (device is null) return null;

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var now = DateTime.UtcNow;
            var seen = await ctx.UserDevices.FirstOrDefaultAsync(d => d.UserId == userId && d.Device == device, ct);
            if (seen is null)
            {
                if (!await ctx.Users.AnyAsync(u => u.Id == userId, ct)) return null;
                seen = new UserDevice { Id = Guid.NewGuid(), UserId = userId, Device = device, FirstSeenAt = now, LastSeenAt = now };
                ctx.UserDevices.Add(seen);
            }

            var newAddress = ipAddress is not null && ipAddress != seen.IpAddress;
            var stale = now - seen.LastSeenAt >= Refresh;
            if (ctx.Entry(seen).State != EntityState.Added && !newAddress && !stale) return null;

            seen.LastSeenAt = now;
            if (ipAddress is not null)
            {
                if (newAddress) seen.Location = null;
                seen.IpAddress = ipAddress;
                seen.IpSeenAt = now;
            }

            var cutoff = now - UserDevice.KeepAddressFor;
            foreach (var old in await ctx.UserDevices.Where(d => d.IpSeenAt < cutoff && d.Id != seen.Id).ToListAsync(ct))
                (old.IpAddress, old.Location, old.IpSeenAt) = (null, null, null);

            await ctx.SaveChangesAsync(ct);
            return newAddress ? seen.Id : null;
        }
        catch (Exception ex)
        {
            // A warning, not an error: this must never break a page or email anyone.
            logger.LogWarning(ex, "Could not record the device for a page load");
            return null;
        }
    }

    public async Task LocateAsync(Guid deviceId, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var row = await ctx.UserDevices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
            if (row?.IpAddress is not { } address) return;

            var location = await locator.LocateAsync(address, ct);
            if (location is null) return;

            row.Location = location.Length > 200 ? location[..200] : location;
            await ctx.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not look up where an address is");
        }
    }
}
