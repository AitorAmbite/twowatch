using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using TwoWatch.Components;
using TwoWatch.Data;
using TwoWatch.Rooms;
using TwoWatch.Services;

var builder = WebApplication.CreateBuilder(args);
var dataDir = builder.Configuration["DataDir"] ?? Path.Combine(builder.Environment.ContentRootPath, "data");
Directory.CreateDirectory(dataDir);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSignalR();
builder.Services.AddSingleton<RoomState>();
builder.Services.AddHttpClient("youtube", c => { c.Timeout = TimeSpan.FromSeconds(5); c.MaxResponseContentBufferSize = 64 * 1024; });

builder.Services.AddDbContext<AppDb>(o => o.UseSqlite($"Data Source={Path.Combine(dataDir, "twowatch.db")}"));
builder.Services.AddScoped<AccessCodeService>();

// Las claves de las cookies sobreviven a reinicios del contenedor.
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")))
    .SetApplicationName("twowatch");

// Sin sesión => 404 (no se revela que la sala existe).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "tw.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 404; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 404; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization();

// Freno a la fuerza bruta sobre el código.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("acceso", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// Detrás de un proxy inverso (TWOWATCH_BEHIND_PROXY=true) se toma la IP real de X-Forwarded-For.
// Solo activar si el contenedor NO es accesible directamente, o la IP podría falsificarse.
var behindProxy = builder.Configuration.GetValue<bool>("TWOWATCH_BEHIND_PROXY");
if (behindProxy)
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        o.ForwardLimit = 1;
    });

var app = builder.Build();
if (behindProxy) app.UseForwardedHeaders();

// Base de datos y código inicial (TWOWATCH_ACCESS_CODE). Nunca se guarda en claro.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    db.Database.EnsureCreated();
    // Sin migraciones: añade la tabla si la base de datos es anterior a ella.
    db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS RoomSaves (Id INTEGER NOT NULL PRIMARY KEY, QueueJson TEXT NOT NULL, \"Index\" INTEGER NOT NULL)");
    var codes = scope.ServiceProvider.GetRequiredService<AccessCodeService>();
    var room = app.Services.GetRequiredService<RoomState>();
    room.Load();
    _ = room.FetchTitlesAsync();
    var seed = builder.Configuration["TWOWATCH_ACCESS_CODE"];
    if (!string.IsNullOrWhiteSpace(seed)) await codes.SetAsync(seed);
    else if (!await codes.AnyAsync())
        app.Logger.LogWarning("No hay código de acceso. Define TWOWATCH_ACCESS_CODE para poder entrar.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

app.MapPost("/acceso", async (AccessCodeService codes, HttpContext ctx) =>
{
    // Token antiforgery inválido o ausente => 400 (no 500).
    if (ctx.Features.Get<IAntiforgeryValidationFeature>()?.IsValid != true || !ctx.Request.HasFormContentType)
        return Results.Text("Solicitud no válida", statusCode: 400);
    var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
    string? name = form["name"], code = form["code"];
    name = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
    if (name.Length is 0 or > 20 || !await codes.VerifyAsync(code ?? "", ctx.RequestAborted))
        return Results.Redirect("/?error=1");

    var id = new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(new ClaimsPrincipal(id));
    return Results.Redirect("/sala");
}).WithMetadata(new RequireAntiforgeryTokenAttribute()).RequireRateLimiting("acceso");

app.MapPost("/salir", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync();
    return Results.Redirect("/");
}).RequireAuthorization();

app.MapHub<RoomHub>("/hubs/sala");
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
