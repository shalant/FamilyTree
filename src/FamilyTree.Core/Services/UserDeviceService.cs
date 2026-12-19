using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

public class UserDeviceService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<UserDeviceService> logger) : IUserDeviceService
{
    // Page loads come in bunches; an hour is fine enough for "when did they last use it".
    internal static readonly TimeSpan Refresh = TimeSpan.FromHours(1);

    public async Task RecordAsync(Guid userId, string? userAgent, CancellationToken ct = default)
    {
        var device = DeviceName.From(userAgent);
        if (device is null) return;

        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var now = DateTime.UtcNow;
            var seen = await ctx.UserDevices.FirstOrDefaultAsync(d => d.UserId == userId && d.Device == device, ct);
            if (seen is null)
            {
                if (!await ctx.Users.AnyAsync(u => u.Id == userId, ct)) return;
                ctx.UserDevices.Add(new UserDevice { Id = Guid.NewGuid(), UserId = userId, Device = device, FirstSeenAt = now, LastSeenAt = now });
            }
            else if (now - seen.LastSeenAt >= Refresh)
                seen.LastSeenAt = now;
            else
                return;

            await ctx.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // A warning, not an error: this must never break a page or email anyone.
            logger.LogWarning(ex, "Could not record the device for a page load");
        }
    }
}
