using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Admin;
using FamilyTree.Web.App;
using FamilyTree.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;

Console.WriteLine(">>> Program.cs started");

var builder = WebApplication.CreateBuilder(args);

// Load User Secrets FIRST
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>();

    // CreateBuilder already adds environment variables, but at a LOWER precedence
    // than the user secrets just added above — re-adding here makes env vars win
    // over a developer's local secrets.json for the same key. Without this, an
    // env-var override (e.g. ConnectionStrings__DefaultConnection, set by the E2E
    // test harness to point at a disposable test database) is silently ignored in
    // favor of whatever the developer has in user secrets, which — for a machine
    // set up per this repo's own docs — is their real local dev database. No
    // effect on Azure App Service, which never uses user secrets in the first
    // place, so this only changes local-dev-with-secrets behavior.
    builder.Configuration.AddEnvironmentVariables();
}

// ── Services ──────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddAntiforgery();

// A year, not the 30-day default. No includeSubDomains: other hosts on the domain aren't this app's.
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddMudServices();

// Static assets only (CSS/JS/fonts/SVG) — deliberately excludes text/html and JSON.
// Two reasons: (1) BREACH-style compression-oracle risk — dynamic Razor Component
// responses embed per-request antiforgery tokens next to attacker-reflected query
// values (e.g. Register.razor's ?email= prefill), and compression ratio can leak
// bytes of a secret placed alongside attacker-controlled input; static assets carry
// no secrets, so they're safe to compress. (2) the SignalR /_blazor endpoint's own
// negotiate/handshake traffic and the live WebSocket upgrade are untouched either
// way — response compression only wraps ordinary HTTP response bodies, but the path
// is excluded below too, defense-in-depth. MudBlazor.min.css alone is 608 KiB
// uncompressed and was measured as the single largest render-blocking resource on
// the production site (Lighthouse: ~3.1s of its ~4.85s total render-blocking time).
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes =
    [
        "text/css",
        "application/javascript",
        "text/javascript",
        "application/wasm",
        "image/svg+xml",
        "font/woff2",
        "font/woff",
    ];
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

// Typed HTTP clients — point at the API
//var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"]
//    ?? "https://localhost:7001";
var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"]
    ?? "https://localhost:44367";

//builder.Services.AddHttpClient<IPersonService, PersonService>(client =>
//{
//    client.BaseAddress = new Uri(apiBaseUrl);
//});

//builder.Services.AddHttpClient<IRelationshipService, RelationshipService>(client =>
//{
//    client.BaseAddress = new Uri(apiBaseUrl);
//});



builder.Services.AddSingleton<TreeChangeSignal>();
builder.Services.AddHostedService<LayoutWarmer>();
// Looks for a better drawing at night, or when several people were just added.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SiteActivity>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler>(s => s.GetRequiredService<SiteActivity>());
builder.Services.AddSingleton<LayoutImprover>();
builder.Services.AddSingleton<FoldAdvisor>();
builder.Services.AddScoped<ISavedFoldService, SavedFoldService>();
builder.Services.AddHostedService(s => s.GetRequiredService<LayoutImprover>());
builder.Services.AddSingleton<PhotoChangeSignal>();
builder.Services.AddHostedService<PhotoThumbnailer>();
builder.Services.AddDbContextFactory<AppDbContext>((services, options) =>
{
    // EnableRetryOnFailure: a dropped/rejected connection (e.g. a SQL Server-in-container
    // still finishing startup right after its health check reports healthy — observed
    // directly in CI as intermittent "Login failed for user 'sa'" / "Cannot open database"
    // errors) is a transient fault, not a real failure. Without this, EF throws immediately
    // instead of retrying, which is exactly the class of error the exception message itself
    // recommends this fix for.
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure());
    options.AddInterceptors(services.GetRequiredService<TreeChangeSignal>(),
        services.GetRequiredService<PhotoChangeSignal>());
});

// ── Rate limiting ─────────────────────────────────────────────
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(LoginRateLimit.Policy, LoginRateLimit.Partition);
    options.OnRejected = async (ctx, _) =>
    {
        ctx.HttpContext.Response.Redirect("/?loginError=toomany");
        await Task.CompletedTask;
    };
});

var identityBuilder = builder.Services.AddIdentityCore<AppUser>(options =>
{
    options.Password.RequiredLength = 10;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<AppDbContext>()
.AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
.AddDefaultTokenProviders();

builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:SmtpHost"]))
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddScoped<IEmailSender, LogEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IImportService, ClaudeImportService>();
builder.Services.AddHttpClient("anthropic");
builder.Services.AddScoped<IPersonService, PersonService>();
builder.Services.AddScoped<IRelationshipService, RelationshipService>();
builder.Services.AddScoped<IMediumService, MediumService>();
builder.Services.AddScoped<IMediaAccessService, MediaAccessService>();
builder.Services.AddScoped<IStoryService, StoryService>();
builder.Services.AddScoped<ILifeEventService, LifeEventService>();
builder.Services.AddScoped<IPlacementService, PlacementService>();
builder.Services.AddScoped<IStoryInviteService, StoryInviteService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IUserMessageService, UserMessageService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAdminActivityService, AdminActivityService>();
builder.Services.AddScoped<IAdminAuditService, AdminAuditService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IUserDeviceService, UserDeviceService>();
builder.Services.AddHttpClient<IIpLocator, IpWhoIsLocator>(http => http.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddScoped<IDataIntegrityService, DataIntegrityService>();
builder.Services.AddScoped<IDataCheckService, DataCheckService>();
builder.Services.AddScoped<ILayoutExportService, LayoutExportService>();
builder.Services.AddScoped<IFamilyFileImportService, FamilyFileImportService>();
builder.Services.AddScoped<ISavedLayoutService, SavedLayoutService>();
builder.Services.AddScoped<IBlobStorageService, BlobStorageService>();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<ViewPreferences>();
builder.Services.AddScoped<ToastService>();
// Admin > Problems: red toasts and logged errors (ProblemRecording.cs).
builder.Services.AddSingleton<ProblemQueue>();
builder.Services.AddSingleton<LayoutWatch>();
builder.Services.AddSingleton<ILoggerProvider, ProblemLoggerProvider>();
builder.Services.AddHostedService<ProblemWriter>();
builder.Services.AddScoped<IToastProblemRecorder, ToastProblemRecorder>();
builder.Services.AddScoped<IProblemService, ProblemService>();
builder.Services.AddSingleton<UploadAlertThrottle>();
builder.Services.AddScoped<IUploadFailureReporter, UploadFailureReporter>();
builder.Services.AddScoped<TreeContextService>();
builder.Services.AddScoped<FamilyTreeLayoutEngine>();
builder.Services.AddScoped<TimelineLayoutEngine>();
builder.Services.AddScoped<BestTimelineLayoutEngine>();
// Which layout engine draws the tree (ADR 004): Layout:Engine sets the site default, "Legacy"
// (the archived FamilyTreeLayoutEngine, used when unset), "TimelineBest" (the best prototype
// version so far, frozen) or "Timeline" (the newest prototype code); set it
// in user secrets or as Layout__Engine on the App Service. LayoutEngineSelector lets a viewer
// switch for themselves among the engines open to them (the prototype versions: super-user only).
builder.Services.AddScoped<LayoutEngineSelector>();
builder.Services.AddScoped<IFamilyTreeLayoutEngine, SelectedLayoutEngine>();
builder.Services.AddScoped<SvgExportService>();
builder.Services.AddScoped<IGedcomExportService, GedcomExportService>();
builder.Services.AddSingleton(_ =>
{
    var connectionString = builder.Configuration["AzureStorage:ConnectionString"];
    // Fall back to local emulator so the app starts even without a storage account
    // configured. IsNullOrWhiteSpace, not just null-coalescing on null — an explicitly
    // empty value (e.g. a config override set to "" rather than omitted entirely) hit
    // BlobServiceClient's own ArgumentNullException otherwise, matching the same
    // IsNullOrWhiteSpace pattern already used for Email:SmtpHost and SuperUser:Email
    // above/below.
    return new Azure.Storage.Blobs.BlobServiceClient(
        string.IsNullOrWhiteSpace(connectionString) ? "UseDevelopmentStorage=true" : connectionString);
});

// ── Auth ──────────────────────────────────────────────────────
builder.Services.AddHttpContextAccessor();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();

var devAuthEnabled = builder.Configuration.GetValue<bool>("DevAuth:Enabled");

if (devAuthEnabled && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException(
        "DevAuth:Enabled is true in a non-Development environment. " +
        "This is a critical security misconfiguration. Startup aborted.");

if (devAuthEnabled)
{
    var dev = builder.Configuration.GetSection("DevAuth");
    builder.Services.AddAuthentication("DevAuth")
        .AddScheme<DevAuthOptions, DevAuthHandler>("DevAuth", opts =>
        {
            opts.Email       = dev["Email"]       ?? "dev@arborkin.local";
            opts.DisplayName = dev["DisplayName"] ?? "Dev User";
            opts.UserId      = dev["UserId"]      ?? "00000000-0000-0000-0000-000000000001";
            opts.Roles       = dev.GetSection("Roles").Get<List<string>>() ?? ["Admin", "Member"];
        });
}
else
{
    identityBuilder.AddSignInManager();

    var authBuilder = builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
        .AddCookie(IdentityConstants.ApplicationScheme, options =>
        {
            options.Cookie.Name = ".ArborKin.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            options.LoginPath = "/";
            // S7 (docs/security.md, 2026-10-25): re-read the user every few minutes, so a
            // password reset or a role change (both rotate the security stamp) ends other
            // sessions, and changed claims (Admin, FamilyId) reach the cookie, instead of
            // the 14-day cookie carrying them unchecked.
            options.Events.OnValidatePrincipal = AuthSetup.ValidateAppCookieAsync;
        })
        .AddCookie(IdentityConstants.ExternalScheme)
        // Never used (no 2FA), but SecurityStampValidator signs out of the remember-me
        // scheme when it rejects a cookie, and threw (500) while it wasn't registered.
        .AddCookie(IdentityConstants.TwoFactorRememberMeScheme)
        .AddCookie(IdentityConstants.TwoFactorUserIdScheme);

    builder.Services.Configure<SecurityStampValidatorOptions>(o =>
        o.ValidationInterval = builder.Configuration.GetValue("Auth:SessionCheckInterval", TimeSpan.FromMinutes(5)));
    // The cookie check above only runs on HTTP requests; this one re-checks open circuits.
    builder.Services.AddScoped<AuthenticationStateProvider, SecurityStampRevalidatingAuthStateProvider>();

    var googleId     = builder.Configuration["Google:ClientId"];
    var googleSecret = builder.Configuration["Google:ClientSecret"];
    if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret))
        authBuilder.AddArborKinGoogle(googleId, googleSecret);
}

// ── Pipeline ──────────────────────────────────────────────────
var app = builder.Build();

// Auto-run EF migrations on startup (idempotent — already-applied migrations are skipped)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var migrationLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await db.Database.MigrateAsync(cts.Token);
        migrationLogger.LogInformation("Database migrations applied successfully.");
    }
    catch (OperationCanceledException ex)
    {
        migrationLogger.LogCritical(ex,
            "Database migration timed out after 60 seconds. The application will not start.");
        await TryNotifyMigrationFailureAsync(scope, migrationLogger,
            "Database migration timed out after 60 seconds.", ex);
        throw;
    }
    catch (Exception ex)
    {
        migrationLogger.LogCritical(ex,
            "Database migration failed. The application will not start.");
        // Rethrow rather than continue: serving requests against a schema the code
        // doesn't match (missing tables/columns) would fail unpredictably across the
        // app instead of failing loudly and immediately here.
        await TryNotifyMigrationFailureAsync(scope, migrationLogger,
            "Database migration failed.", ex);
        throw;
    }
}

// Best-effort data integrity check: catches a live Relationship left pointing at a
// soft-deleted Person (drift PersonService.DeleteAsync's cascade should prevent, but a
// bug elsewhere bypassing it has caused before — see the Elliot Rosenberg incident,
// docs/TodoList.md). Auto-fixes by soft-deleting the orphaned relationship, then alerts
// so the underlying cause still gets investigated rather than silently healing forever.
// Never blocks or fails startup — this is a "nice to catch," not a schema-correctness
// gate like the migration check above.
using (var scope = app.Services.CreateScope())
{
    var integrityLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var integrityService = scope.ServiceProvider.GetRequiredService<IDataIntegrityService>();
        var result = await integrityService.FixOrphanedRelationshipsAsync();
        if (result.Success && result.Data is { Count: > 0 } fixes)
            await TryNotifyOrphanedRelationshipsFixedAsync(scope, integrityLogger, fixes);
    }
    catch (Exception ex)
    {
        integrityLogger.LogError(ex, "Startup data integrity check failed to run.");
    }
}

async Task TryNotifyOrphanedRelationshipsFixedAsync(
    IServiceScope scope, ILogger logger, List<OrphanedRelationshipFixDto> fixes)
{
    try
    {
        var alertEmail = app.Configuration["Ops:AlertEmail"] ?? app.Configuration["SuperUser:Email"];
        if (string.IsNullOrWhiteSpace(alertEmail))
        {
            logger.LogWarning(
                "No Ops:AlertEmail or SuperUser:Email configured — skipping orphaned-relationship notification.");
            return;
        }

        var rows = string.Join("", fixes.Select(f =>
            $"<li>{System.Net.WebUtility.HtmlEncode(f.Type)}: " +
            $"{System.Net.WebUtility.HtmlEncode(f.PersonAName)} ↔ {System.Net.WebUtility.HtmlEncode(f.PersonBName)}</li>"));
        var html = $"""
            <p><strong>Startup data integrity check auto-fixed {fixes.Count} orphaned relationship(s).</strong></p>
            <p>Each one was a live relationship pointing at a Person that's soft-deleted outside the normal
            delete cascade — a sign some code path is bypassing <code>PersonService.DeleteAsync</code>.
            The relationships themselves have already been soft-deleted to match; this email is only the
            "please go find out why" signal.</p>
            <ul>{rows}</ul>
            <p>Environment: {app.Environment.EnvironmentName}</p>
            <p>Time (UTC): {DateTime.UtcNow:u}</p>
            """;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        await emailSender.SendAsync(
            alertEmail, "ArborKin: orphaned relationships auto-fixed", html, cts.Token);
    }
    catch (Exception notifyEx)
    {
        logger.LogError(notifyEx, "Failed to send orphaned-relationship notification email.");
    }
}

// Best-effort email alert on migration failure — failures here must never mask
// the original migration exception, so every failure mode is swallowed and logged.
async Task TryNotifyMigrationFailureAsync(
    IServiceScope scope, ILogger logger, string summary, Exception ex)
{
    try
    {
        var alertEmail = app.Configuration["Ops:AlertEmail"] ?? app.Configuration["SuperUser:Email"];
        if (string.IsNullOrWhiteSpace(alertEmail))
        {
            logger.LogWarning(
                "No Ops:AlertEmail or SuperUser:Email configured — skipping migration failure notification.");
            return;
        }

        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var html = $"""
            <p><strong>{summary}</strong></p>
            <p>Environment: {app.Environment.EnvironmentName}</p>
            <p>Time (UTC): {DateTime.UtcNow:u}</p>
            <pre style="white-space:pre-wrap;">{System.Net.WebUtility.HtmlEncode(ex.ToString())}</pre>
            """;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await emailSender.SendAsync(
            alertEmail, "ArborKin: deployment failed (database migration)", html, cts.Token);
    }
    catch (Exception notifyEx)
    {
        logger.LogError(notifyEx, "Failed to send migration-failure notification email.");
    }
}

// First, so everything after it sees the client's address and scheme. Skipped when the host
// already does this (FORWARDEDHEADERS_ENABLED): running it twice would read a second entry,
// one the client chose.
if (!app.Environment.IsDevelopment()
    && !string.Equals(app.Configuration["FORWARDEDHEADERS_ENABLED"], "true", StringComparison.OrdinalIgnoreCase))
{
    app.UseForwardedHeaders(LoginRateLimit.ForwardedHeaders());
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// MapRazorComponents only serves paths matching an actual @page route — a genuinely
// unmatched URL (bad link, stale bookmark, typo) falls straight through to a raw,
// unstyled 404 with no Blazor circuit ever starting, so Routes.razor's <NotFound>
// never gets a chance to render. Re-executing 404s through /not-found renders the
// same ErrorStateCard while preserving the real 404 status code for HTTP correctness.
app.UseStatusCodePagesWithReExecute("/not-found", "?statusCode={0}");

app.UseHttpsRedirection();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Permissions-Policy"] =
        "geolocation=(), microphone=(), camera=(), usb=(), payment=()";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "img-src 'self' data: blob: https:; " +
        "connect-src 'self' wss: ws:; " +
        "font-src 'self' data: https://fonts.gstatic.com; " +
        "frame-ancestors 'none';";
    await next();
});

app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/_blazor"),
    branch => branch.UseResponseCompression());
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // A "?v=" URL changes when its file does (App.razor's AssetVersion), so it can be kept for
        // good. Images have fixed URLs, so only a week. Anything else keeps the browser's default,
        // so a deploy is never hidden behind an old script or stylesheet.
        if (ctx.Context.Request.Query.ContainsKey("v"))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        else if (ctx.File.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                 || ctx.File.Name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=604800";
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseDeviceRecording();
app.UseAntiforgery();

// For the App Service health check and an outside availability test: "Healthy" or "Unhealthy",
// nothing else.
app.MapHealthChecks("/health");

app.MapRazorComponents<App>()
   .AddInteractiveServerRenderMode();

// ── Auth endpoints (only when real auth is active) ─────────────
if (!devAuthEnabled)
{
    app.MapPost("/auth/do-login", async (
        HttpContext ctx,
        IAntiforgery antiforgery,
        Microsoft.AspNetCore.Identity.SignInManager<FamilyTree.Core.Models.AppUser> signInManager,
        Microsoft.AspNetCore.Identity.UserManager<FamilyTree.Core.Models.AppUser> userManager) =>
    {
        try
        {
            await antiforgery.ValidateRequestAsync(ctx);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.LocalRedirect("/?loginError=csrf");
        }

        var form = await ctx.Request.ReadFormAsync();
        var email     = form["email"].ToString();
        var password  = form["password"].ToString();
        var returnUrl = form["returnUrl"].ToString();

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return Results.LocalRedirect(LoginRedirect.LoginError("missing", returnUrl));

        var result = await signInManager.PasswordSignInAsync(email, password,
            isPersistent: true, lockoutOnFailure: true);

        if (result.IsLockedOut)
            return Results.LocalRedirect(LoginRedirect.LoginError("locked", returnUrl));

        if (!result.Succeeded)
            return Results.LocalRedirect(LoginRedirect.LoginError("invalid", returnUrl));

        // A deep link (/?ReturnUrl=/admin from the cookie challenge) wins over the saved
        // focus person; LoginRedirect only honours paths on this site (S9, 2026-10-25).
        var user = await userManager.FindByEmailAsync(email);
        return Results.LocalRedirect(LoginRedirect.AfterSignIn(returnUrl, user?.FocusPersonId ?? user?.PersonId));
    }).RequireRateLimiting(LoginRateLimit.Policy);

    app.MapPost("/auth/do-logout", async (
        HttpContext ctx,
        IAntiforgery antiforgery,
        Microsoft.AspNetCore.Identity.SignInManager<FamilyTree.Core.Models.AppUser> signInManager) =>
    {
        try
        {
            await antiforgery.ValidateRequestAsync(ctx);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.LocalRedirect("/");
        }

        await signInManager.SignOutAsync();
        return Results.LocalRedirect("/");
    });

    // ── Google OAuth ───────────────────────────────────────────────
    app.MapGet("/auth/google", async (
        string? returnUrl,
        Microsoft.AspNetCore.Identity.SignInManager<FamilyTree.Core.Models.AppUser> signInManager,
        IAuthenticationSchemeProvider schemes) =>
    {
        var scheme = await schemes.GetSchemeAsync("Google");
        if (scheme == null)
            return Results.LocalRedirect(LoginRedirect.LoginError("google_unavailable", returnUrl));

        var safeReturn = LoginRedirect.SafeReturnUrl(returnUrl);
        var callback = safeReturn == null
            ? "/auth/google-callback"
            : $"/auth/google-callback?returnUrl={Uri.EscapeDataString(safeReturn)}";
        var props = signInManager.ConfigureExternalAuthenticationProperties("Google", callback);
        return Results.Challenge(props, ["Google"]);
    });

    app.MapGet("/auth/google-callback", async (
        string? returnUrl,
        HttpContext httpContext,
        Microsoft.AspNetCore.Identity.SignInManager<FamilyTree.Core.Models.AppUser> signInManager,
        Microsoft.AspNetCore.Identity.UserManager<FamilyTree.Core.Models.AppUser> userManager,
        IAuthService authService) =>
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info == null)
            return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
        // Read once; the Google identity must not outlive this request in any cookie.
        await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
            return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
        var verified = string.Equals(
            info.Principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);

        // Existing external login → sign straight in
        var signInResult = await signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: true, bypassTwoFactor: true);
        if (signInResult.Succeeded)
        {
            var u = await userManager.FindByEmailAsync(email);
            return Results.LocalRedirect(LoginRedirect.AfterSignIn(returnUrl, u?.FocusPersonId ?? u?.PersonId));
        }

        // Email account exists but Google not yet linked → link and sign in, only for an
        // address Google has verified: the address is all that ties the two together.
        var existing = await userManager.FindByEmailAsync(email);
        if (existing != null)
        {
            if (!verified)
                return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
            var linked = await userManager.AddLoginAsync(existing, info);
            if (!linked.Succeeded)
                return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
            await signInManager.SignInAsync(existing, isPersistent: true);
            return Results.LocalRedirect(LoginRedirect.AfterSignIn(returnUrl, existing.FocusPersonId ?? existing.PersonId));
        }

        // Brand-new user: an account if the registration mode allows it, which in
        // invite-only mode means an open invite for this (verified) address.
        var firstName = info.Principal.FindFirstValue(ClaimTypes.GivenName) ?? "";
        var lastName  = info.Principal.FindFirstValue(ClaimTypes.Surname)   ?? "";
        if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
            firstName = email.Split('@')[0];

        var registered = await authService.RegisterExternalAsync(email, firstName, lastName, verified);
        if (!registered.Success)
        {
            var code = registered.Message switch
            {
                AuthService.RegistrationClosed        => "closed",
                AuthService.NoInviteForExternalSignIn => "noinvite",
                _                                     => "google_error",
            };
            return Results.LocalRedirect(LoginRedirect.LoginError(code, returnUrl));
        }

        var newUser = await userManager.FindByIdAsync(registered.Data.ToString());
        if (newUser == null)
            return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
        var added = await userManager.AddLoginAsync(newUser, info);
        if (!added.Succeeded)
            return Results.LocalRedirect(LoginRedirect.LoginError("google_error", returnUrl));
        await signInManager.SignInAsync(newUser, isPersistent: true);
        return Results.LocalRedirect(LoginRedirect.AfterSignIn(returnUrl, null));
    });
}

// ── Bootstrap super-user (idempotent) ─────────────────────────
var superUserEmail = app.Configuration["SuperUser:Email"];
if (!string.IsNullOrWhiteSpace(superUserEmail))
{
    using var scope = app.Services.CreateScope();
    var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    var su = await userMgr.FindByEmailAsync(superUserEmail);
    if (su != null && !su.IsSuperUser)
    {
        su.IsSuperUser = true;
        await userMgr.UpdateAsync(su);
        app.Logger.LogInformation("Bootstrapped super-user: {Email}", superUserEmail);
    }
}

// ── Media (S8, docs/security.md, 2026-10-25) ────────────────────
// Photos are served here, not from public blob URLs, so the storage container can be
// private: read DTOs carry /media/{blob} (MediaPaths), and IMediaAccessService serves a
// file only to the family of the person it belongs to. The invite route is for the story
// invite email and the signed-out respond page; the invite token is the credential.
app.MapGet("/media/{blobName}", async (string blobName, string? size, HttpContext ctx, IMediaAccessService media, CancellationToken ct) =>
    MediaResult(ctx, size == "small" ? await media.OpenSmallAsync(blobName, ct) : await media.OpenAsync(blobName, ct)))
   .RequireAuthorization();

app.MapGet("/media/invite/{token}", async (string token, HttpContext ctx, IMediaAccessService media, CancellationToken ct) =>
    MediaResult(ctx, await media.OpenInvitePhotoAsync(token, ct)))
   .AllowAnonymous();

static IResult MediaResult(HttpContext ctx, FamilyTree.Shared.ServiceResponse<MediaContent> result)
{
    if (!result.Success || result.Data is null) return Results.NotFound();

    // Private: the browser may keep it, shared caches may not (access depends on who asks).
    // The sandbox CSP stops a file that somehow isn't an image from running as a page.
    ctx.Response.Headers.CacheControl = "private, max-age=3600";
    ctx.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
    var file = result.Data;
    return file.Inline
        ? Results.Stream(file.Content, file.ContentType)
        : Results.File(file.Content, file.ContentType, fileDownloadName: "download");
}

// ── GEDCOM export endpoint ──────────────────────────────────────
app.MapGet("/export/gedcom", async (
    IGedcomExportService gedcom,
    CancellationToken ct) =>
{
    var content = await gedcom.ExportAsync(ct);
    var bytes = Encoding.UTF8.GetBytes(content);
    return Results.File(bytes, "text/x-gedcom", "family-tree.ged");
}).RequireAuthorization();

app.Run();