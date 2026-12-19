using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using FamilyTree.Core.Models;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Web.Services;

/// <summary>
/// Google sign-in and the app cookie's per-request check, kept out of Program.cs so tests
/// can build the same registration.
/// </summary>
public static class AuthSetup
{
    /// <summary>
    /// Google writes its result to the external cookie, which /auth/google-callback reads
    /// and turns into an account sign-in. Left unset, Google signs in to the default scheme:
    /// <c>AddAuthentication(IdentityConstants.ApplicationScheme)</c> makes that the app's own
    /// cookie (full <c>AddIdentity</c> would have pointed it at the external one). Until
    /// 2026-10-25 every Google sign-in became an app session for the bare Google identity,
    /// invited or not, with no account behind it and so an empty tree, and the callback
    /// never found a sign-in to link or register.
    /// </summary>
    public static AuthenticationBuilder AddArborKinGoogle(
        this AuthenticationBuilder builder, string clientId, string clientSecret) =>
        builder.AddGoogle(options =>
        {
            options.ClientId     = clientId;
            options.ClientSecret = clientSecret;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            // Not mapped by default; an invite is claimed, and an existing account linked,
            // by address alone, so only a verified one may (AuthService.RegisterExternalAsync).
            options.ClaimActions.MapJsonKey("email_verified", "email_verified");
            options.Events.OnRemoteFailure = HandleRemoteFailure;
        });

    /// <summary>
    /// Google's callback failed inside the handler ("oauth state was missing or invalid": the
    /// browser came back without the correlation cookie, from a double click, a stale or
    /// bookmarked callback URL, a second tab, or an in-app browser). Left unhandled it is a
    /// 500 error page plus a "something broke" email (found live 2026-12-18). It is a user
    /// retry, not an app fault, so send them to sign-in with the usual Google error, logged
    /// as a warning (a logged error would email).
    /// </summary>
    internal static Task HandleRemoteFailure(RemoteFailureContext context)
    {
        context.HttpContext.RequestServices.GetService<ILoggerFactory>()?
            .CreateLogger("FamilyTree.Web.GoogleSignIn")
            .LogWarning(context.Failure, "Google sign-in failed before reaching the callback");

        // Listed in Admin > Problems (no email) with the address and browser, so a repeat can be
        // told apart: one address hammering the callback is a scanner, an in-app browser name
        // points at the cause. Kept 90 days with the rest of that list (Privacy.razor says so).
        context.HttpContext.RequestServices.GetService<ProblemQueue>()?.Add(new Problem
        {
            Kind = Problem.Shown,
            Page = "/auth/google-callback",
            Message = "Google sign-in failed before sign-in finished.",
            Detail = $"Reason: {context.Failure?.GetBaseException().Message}\n" +
                     $"Address: {context.HttpContext.Connection.RemoteIpAddress}\n" +
                     $"Browser: {context.Request.Headers.UserAgent}",
        });

        var returnUrl = context.Request.Query["returnUrl"].ToString();
        context.Response.Redirect(LoginRedirect.LoginError("google_error", returnUrl));
        context.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Every request: a cookie whose user ID isn't an account ID (one of the Google-identity
    /// sessions above) is signed out at once, rather than reaching the stamp check, whose
    /// user lookup throws on an ID that isn't a GUID. Then the stamp check (S7), which runs
    /// once per <c>Auth:SessionCheckInterval</c>.
    /// </summary>
    public static async Task ValidateAppCookieAsync(CookieValidatePrincipalContext context)
    {
        if (!IsAccountPrincipal(context.Principal))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }

    internal static bool IsAccountPrincipal(ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out _);
}
