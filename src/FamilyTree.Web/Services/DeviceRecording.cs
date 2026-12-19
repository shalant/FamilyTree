using System.Security.Claims;
using FamilyTree.Core.Services;

namespace FamilyTree.Web.Services;

public static class DeviceRecording
{
    // Records the device when a signed-in person loads a page. Sign-in alone isn't enough:
    // family members stay signed in for weeks. Files, the circuit and fetches are skipped.
    public static IApplicationBuilder UseDeviceRecording(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            if (HttpMethods.IsGet(ctx.Request.Method)
                && ctx.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                await ctx.RequestServices.GetRequiredService<IUserDeviceService>()
                    .RecordAsync(userId, ctx.Request.Headers.UserAgent, ctx.RequestAborted);
            }

            await next();
        });
}
