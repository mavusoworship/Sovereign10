using Sovereign10.Data;
using Sovereign10.Shared.Services;
using Sovereign10.Web.Components;
using Sovereign10.Web.Services;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();


builder.Services.AddSingleton<IFormFactor, FormFactor>();

var mongoSettings = builder.Configuration.GetSection("MongoDb").Get<MongoDbSettings>()
                    ?? new MongoDbSettings();
builder.Services.AddSingleton(mongoSettings);
builder.Services.AddSingleton<MongoDbContext>();

var app = builder.Build();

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

app.Run();