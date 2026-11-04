using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.RateLimiting;
using Sovereign10.Data;
using Sovereign10.Data.Admin;
using Sovereign10.Data.Commentary;
using Sovereign10.Data.Countries;
using Sovereign10.Data.Games;
using Sovereign10.Data.Users;
using Sovereign10.Domain.Admin;
using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Contracts;
using Sovereign10.Shared.Services;
using Sovereign10.Web.Admin;
using Sovereign10.Web.Auth;
using Sovereign10.Web.Commentary;
using Sovereign10.Web.Components;
using Sovereign10.Web.Games;
using Sovereign10.Web.Live;
using Sovereign10.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<IFormFactor, FormFactor>();

// API responses show enums as words ("InProgress") rather than numbers
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// MongoDB
var mongoSettings = builder.Configuration.GetSection("MongoDb").Get<MongoDbSettings>()
                    ?? new MongoDbSettings();
builder.Services.AddSingleton(mongoSettings);
builder.Services.AddSingleton<MongoDbContext>();

// Countries
builder.Services.AddSingleton<ICountryRepository, CountryRepository>();
builder.Services.AddSingleton<CountrySeeder>();

// Users & accounts
builder.Services.AddSingleton<UserRepository>();
builder.Services.AddSingleton<IUserRepository>(sp => sp.GetRequiredService<UserRepository>());
builder.Services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddSingleton<PasswordResetRepository>();
builder.Services.AddSingleton<IPasswordResetRepository>(sp => sp.GetRequiredService<PasswordResetRepository>());
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(emailSettings);
builder.Services.AddHttpClient(BrevoEmailSender.HttpClientName);
if (emailSettings.UsesBrevo)
    builder.Services.AddSingleton<IEmailSender, BrevoEmailSender>();
else
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

builder.Services.AddDataProtection().SetApplicationName("Sovereign10");
builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
    new ConfigureOptions<KeyManagementOptions>(options =>
        options.XmlRepository = new MongoKeyRepository(sp.GetRequiredService<MongoDbContext>())));
builder.Services.AddSingleton<AccountService>();

// Games: storage, dice, NPC brain and the service that ties them together
builder.Services.AddSingleton<GameRepository>();
builder.Services.AddSingleton<IGameRepository>(sp => sp.GetRequiredService<GameRepository>());
builder.Services.AddSingleton<IDiceRoller, SecureDiceRoller>();
builder.Services.AddSingleton<INpcStrategy>(_ => new CommanderStrategy());
builder.Services.AddSingleton<NpcTurnRunner>();
builder.Services.AddSingleton<GameLocks>();
builder.Services.AddSingleton<GameService>();
builder.Services.AddScoped<IGameClient, ServerGameClient>();
builder.Services.AddScoped<IAccountClient, ServerAccountClient>();
builder.Services.AddSingleton<PlayerStatsService>();
builder.Services.AddScoped<IPlayerClient, ServerPlayerClient>();

builder.Services.AddSingleton(builder.Configuration.GetSection("Admin").Get<AdminSettings>() ?? new AdminSettings());
builder.Services.AddSingleton<AdminAuditRepository>();
builder.Services.AddSingleton<IAdminAuditRepository>(sp => sp.GetRequiredService<AdminAuditRepository>());
builder.Services.AddSingleton<AdminService>();
builder.Services.AddScoped<IAdminClient, ServerAdminClient>();
builder.Services.AddScoped<GameEffects>();

// Live updates: SignalR hub + notifier that tracks viewers and pushes changes
builder.Services.AddSignalR();
builder.Services.AddSingleton<GameNotifier>();
builder.Services.AddSingleton<IGameUpdates>(sp => sp.GetRequiredService<GameNotifier>());

// AI war correspondent
var commentarySettings = builder.Configuration.GetSection("Commentary").Get<CommentarySettings>()
                         ?? new CommentarySettings();
builder.Services.AddSingleton(commentarySettings);
builder.Services.AddHttpClient(GeminiNarrator.HttpClientName);
builder.Services.AddSingleton<CommentaryRepository>();
builder.Services.AddSingleton<ICommentaryRepository>(sp => sp.GetRequiredService<CommentaryRepository>());
builder.Services.AddSingleton<IWarReportRepository, WarReportRepository>();
builder.Services.AddSingleton<CommentaryStats>();
builder.Services.AddSingleton<GeminiNarrator>();
builder.Services.AddSingleton<IBattleNarrator>(sp => sp.GetRequiredService<GeminiNarrator>());
builder.Services.AddSingleton(new RequestBudget(commentarySettings.RequestsPerMinute, commentarySettings.ReservedForPlayer));
builder.Services.AddSingleton<CommentaryQueue>();
builder.Services.AddHostedService<CommentaryWorker>();

// Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Sovereign10.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";

        // API callers get a proper 401/403 instead of being redirected to the login page
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            const string checkedKey = "s10.checked";
            var now = DateTimeOffset.UtcNow;

            if (context.Properties.Items.TryGetValue(checkedKey, out var last)
                && long.TryParse(last, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
                && now.UtcTicks - ticks < TimeSpan.FromMinutes(5).Ticks)
                return;

            try
            {
                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = userId is null ? null : await users.GetByIdAsync(userId);

                if (user is null || user.IsDisabled)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                context.Properties.Items[checkedKey] = now.UtcTicks.ToString(CultureInfo.InvariantCulture);
                context.ShouldRenew = true;
            }
            catch (Exception ex)
            {
                context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                    .LogWarning(ex, "Could not re-check a signed-in player.");
            }
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy(AdminRules.PolicyName, policy => policy.RequireRole(AdminRules.RoleName)));
builder.Services.AddCascadingAuthenticationState();

// Rate limiting: protects against password guessing and request flooding
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

    options.AddPolicy("game-actions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// ---------- Startup tasks ----------

var seeded = await app.Services.GetRequiredService<CountrySeeder>().SeedAsync();
app.Logger.LogInformation("Seeded {Count} countries into MongoDB.", seeded);

await app.Services.GetRequiredService<UserRepository>().EnsureIndexesAsync();
await app.Services.GetRequiredService<PasswordResetRepository>().EnsureIndexesAsync();
await app.Services.GetRequiredService<AdminAuditRepository>().EnsureIndexesAsync();
await app.Services.GetRequiredService<GameRepository>().EnsureIndexesAsync();
await app.Services.GetRequiredService<CommentaryRepository>().EnsureIndexesAsync();

// ---------- Request pipeline (order matters) ----------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
    await next();
});

app.Use(async (context, next) =>
{
    await next();

    if (context.Response.StatusCode == StatusCodes.Status404NotFound
        && !context.Response.HasStarted
        && HttpMethods.IsGet(context.Request.Method)
        && !context.Request.Path.StartsWithSegments("/api")
        && !context.Request.Path.StartsWithSegments("/hubs")
        && !Path.HasExtension(context.Request.Path.Value))
    {
        context.Response.Redirect("/not-found");
    }
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Sovereign10.Shared._Imports).Assembly);

// ---------- Endpoints ----------

app.MapAccountEndpoints();
app.MapGameEndpoints();
app.MapAdminEndpoints();
app.MapPlayerEndpoints();
app.MapHub<GameHub>("/hubs/game");

app.MapGet("/api/health/db", async (MongoDbContext db, IWebHostEnvironment env) =>
{
    var (ok, error) = await db.PingAsync();
    if (ok) return Results.Ok("MongoDB connected ✅");

    var detail = env.IsDevelopment() ? error : "See server logs.";
    return Results.Problem($"MongoDB connection failed ❌ {detail}");
});

app.MapGet("/api/health/commentary", (GeminiNarrator narrator, CommentaryStats stats, RequestBudget budget) =>
    Results.Ok(new
    {
        aiEnabled = narrator.IsEnabled,
        model = narrator.CurrentModel,
        lastWorkingModel = stats.ActiveModel,
        aiLines = stats.AiLines,
        templateLines = stats.TemplateLines,
        aiCallsLeftThisMinute = budget.Remaining(DateTime.UtcNow),
        lastError = stats.LastError,
        lastErrorAtUtc = stats.LastErrorAtUtc
    }));

// e.g. /api/countries?search=af&minSoldiers=4&sort=Population
app.MapGet("/api/countries", async (ICountryRepository countries,
    string? search, int? minSoldiers, int? maxSoldiers, CountrySort? sort) =>
    Results.Ok(await countries.SearchAsync(
        new CountryQuery(search, minSoldiers, maxSoldiers, sort ?? CountrySort.Name))));

app.Run();
