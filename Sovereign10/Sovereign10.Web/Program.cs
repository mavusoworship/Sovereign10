using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Sovereign10.Data;
using Sovereign10.Data.Countries;
using Sovereign10.Data.Games;
using Sovereign10.Data.Users;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Services;
using Sovereign10.Web.Auth;
using Sovereign10.Web.Components;
using Sovereign10.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<IFormFactor, FormFactor>();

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
builder.Services.AddSingleton<AccountService>();

// Games
builder.Services.AddSingleton<GameRepository>();
builder.Services.AddSingleton<IGameRepository>(sp => sp.GetRequiredService<GameRepository>());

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
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

// ---------- Startup tasks ----------

var seeded = await app.Services.GetRequiredService<CountrySeeder>().SeedAsync();
app.Logger.LogInformation("Seeded {Count} countries into MongoDB.", seeded);

await app.Services.GetRequiredService<UserRepository>().EnsureIndexesAsync();
await app.Services.GetRequiredService<GameRepository>().EnsureIndexesAsync();

// ---------- Request pipeline ----------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Sovereign10.Shared._Imports).Assembly);

// ---------- Endpoints ----------

app.MapAccountEndpoints();

app.MapGet("/api/health/db", async (MongoDbContext db, IWebHostEnvironment env) =>
{
    var (ok, error) = await db.PingAsync();
    if (ok) return Results.Ok("MongoDB connected ✅");

    var detail = env.IsDevelopment() ? error : "See server logs.";
    return Results.Problem($"MongoDB connection failed ❌ {detail}");
});

// e.g. /api/countries?search=af&minSoldiers=4&sort=Population
app.MapGet("/api/countries", async (ICountryRepository countries,
    string? search, int? minSoldiers, int? maxSoldiers, CountrySort? sort) =>
    Results.Ok(await countries.SearchAsync(
        new CountryQuery(search, minSoldiers, maxSoldiers, sort ?? CountrySort.Name))));

// TEMPORARY test links for Phase 6B, only on your own computer. Replaced in Phase 6C.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/dev/new-game", async (string country, ClaimsPrincipal user,
        ICountryRepository countries, IGameRepository games) =>
    {
        try
        {
            var pool = await countries.GetAllAsync();
            var game = GameFactory.CreateNew(
                user.FindFirstValue(ClaimTypes.NameIdentifier)!,
                user.Identity!.Name!,
                country, pool, Random.Shared, new SecureDiceRoller());

            new NpcTurnRunner(new CommanderStrategy()).PlayUntilHumanTurn(game);
            await games.CreateAsync(game.ToSnapshot(), game.UncommittedEvents);

            return Results.Redirect($"/dev/games/{game.Id}");
        }
        catch (GameRuleException ex)
        {
            return Results.BadRequest(ex.Message);
        }
    }).RequireAuthorization();

    app.MapGet("/dev/games/{id}", async (string id, IGameRepository games) =>
    {
        var stored = await games.GetAsync(id);
        if (stored is null) return Results.NotFound();

        var names = stored.Snapshot.Players.ToDictionary(p => p.Id, p => p.Name);
        var events = await games.GetEventsAsync(id);

        return Results.Ok(new
        {
            stored.Version,
            stored.Snapshot.Round,
            stored.Snapshot.Status,
            CurrentPlayer = names[stored.Snapshot.TurnOrder[stored.Snapshot.TurnIndex]],
            Board = stored.Snapshot.Territories.Select(t => $"{t.Name}: {names[t.OwnerId]} ({t.Soldiers})"),
            Feed = events.Select(e => GameEventDescriber.Describe(e, playerId => names[playerId]))
        });
    });
}

app.Run();
