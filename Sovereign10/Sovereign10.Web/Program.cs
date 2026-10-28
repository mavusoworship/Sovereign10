using Sovereign10.Data;
using Sovereign10.Shared.Services;
using Sovereign10.Web.Components;
using Sovereign10.Web.Services;
using Sovereign10.Data.Countries;
using Sovereign10.Domain.Countries;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();


builder.Services.AddSingleton<IFormFactor, FormFactor>();

var mongoSettings = builder.Configuration.GetSection("MongoDb").Get<MongoDbSettings>()
                    ?? new MongoDbSettings();
builder.Services.AddSingleton(mongoSettings);

builder.Services.AddSingleton<MongoDbContext>();

builder.Services.AddSingleton<ICountryRepository, CountryRepository>();

builder.Services.AddSingleton<CountrySeeder>();

var app = builder.Build();

var seeded = await app.Services.GetRequiredService<CountrySeeder>().SeedAsync();
app.Logger.LogInformation("Seeded {Count} countries into MongoDB.", seeded);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Sovereign10.Shared._Imports).Assembly);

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