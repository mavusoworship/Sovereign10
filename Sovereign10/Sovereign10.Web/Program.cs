using Microsoft.AspNetCore.Authentication.Cookies;
using Sovereign10.Data;
using Sovereign10.Data.Countries;
using Sovereign10.Data.Users;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Services;
using Sovereign10.Web.Auth;
using Sovereign10.Web.Components;
using Sovereign10.Web.Services;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();


builder.Services.AddSingleton<IFormFactor, FormFactor>();

// MongoDB: read settings from configuration and share one connection app-wide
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

// Authentication: a secure login cookie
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
builder.Services.AddCascadingAuthenticationState(); // lets pages know who is logged in

var app = builder.Build();



// Load/refresh the country list in MongoDB
var seeded = await app.Services.GetRequiredService<CountrySeeder>().SeedAsync();
app.Logger.LogInformation("Seeded {Count} countries into MongoDB.", seeded);

// Make sure no two users can share an email or username
await app.Services.GetRequiredService<UserRepository>().EnsureIndexesAsync();


if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication(); // 1. who are you? (reads the cookie)
app.UseAuthorization();  // 2. are you allowed?
app.UseAntiforgery();    // 3. is this form genuinely from our site?

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Sovereign10.Shared._Imports).Assembly);



app.MapAccountEndpoints();


app.MapGet("/api/health/db", async (MongoDbContext db, IWebHostEnvironment env) =>
{
    var (ok, error) = await db.PingAsync();
    if (ok) return Results.Ok("MongoDB connected ✅");

    var detail = env.IsDevelopment() ? error : "See server logs.";
    return Results.Problem($"MongoDB connection failed ❌ {detail}");
});


app.MapGet("/api/countries", async (ICountryRepository countries) =>
    Results.Ok(await countries.GetAllAsync()));

app.Run();