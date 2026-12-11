using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace FamilyTree.Web.Services;

/// <summary>
/// The limit on <c>/auth/do-login</c>: five attempts per 15 minutes for each client address.
/// <c>AddFixedWindowLimiter</c> keeps one counter for the whole site, which let anyone block
/// every password sign-in with five requests (found 2026-12-09).
/// </summary>
public static class LoginRateLimit
{
    public const string Policy = "login";
    public const int PermitLimit = 5;

    public static RateLimitPartition<string> Partition(HttpContext context) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PermitLimit,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
            });

    /// <summary>
    /// Behind App Service the connection comes from Azure's front end, so the client's address is
    /// the last X-Forwarded-For entry. Only that entry is read: earlier ones are whatever the
    /// client sent. The front end's own address isn't fixed, hence no known-proxy list.
    /// </summary>
    public static ForwardedHeadersOptions ForwardedHeaders()
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                             | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
        };
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        return options;
    }
}
