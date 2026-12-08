using System.Security.Claims;
using BoardX.Components;
using BoardX.Configuration;
using BoardX.Data;
using BoardX.Models;
using BoardX.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var boardX = BoardXOptions.FromConfiguration(builder.Configuration);
Directory.CreateDirectory(boardX.DataPath);
builder.Services.AddSingleton(boardX);

// Keys on the data volume keep login cookies and encrypted settings valid across container restarts.
builder.Services.AddDataProtection()
    .SetApplicationName("BoardX")
    .PersistKeysToFileSystem(new DirectoryInfo(boardX.KeysPath));

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite(boardX.ConnectionString));

builder.Services.AddSingleton<EncryptionService>();
builder.Services.AddScoped<KanbanService>();
builder.Services.AddScoped<DocsService>();
builder.Services.AddHttpClient("").ConfigurePrimaryHttpMessageHandler((provider) =>
{
    var handler = new HttpClientHandler();

    // Only for proxies that re-sign TLS traffic; off by default because it allows man-in-the-middle attacks.
    if (boardX.AllowInsecureTls)
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

    using var scope = provider.CreateScope();
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    using var db = dbFactory.CreateDbContext();
    var settings = db.SystemSettings.FirstOrDefault();
    var proxyUrl = settings?.TelegramProxyUrl;

    if (string.IsNullOrEmpty(proxyUrl)) return handler;

    handler.Proxy = new System.Net.WebProxy(proxyUrl);
    handler.UseProxy = true;

    return handler;
});
builder.Services.AddScoped<IBackupStrategy, TelegramBackupStrategy>();
builder.Services.AddScoped<IBackupStrategy, EmailBackupStrategy>();
builder.Services.AddScoped<INotifierStrategy, TelegramNotifierStrategy>();
builder.Services.AddScoped<INotifierStrategy, EmailNotifierStrategy>();
builder.Services.AddScoped<NotifierService>();
builder.Services.AddHostedService<DailyBackupService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/login";
});

builder.Services.AddAuthorization();

builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>()
        .CreateDbContext();
    db.Database.Migrate();
    await AdminBootstrapper.EnsureAdminAsync(db, boardX, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

// TLS is normally terminated by a reverse proxy in front of the container, so redirecting is opt-in.
if (boardX.HttpsRedirect)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapPost("/Account/Login", async (
    [FromForm] string username,
    [FromForm] string password,
    HttpContext http,
    KanbanService kanbanService) =>
{
    var user = await kanbanService.GetUserByUsernameAsync(username);
    var result = user is null
        ? PasswordVerificationResult.Failed
        : new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, password);

    if (user is null || result == PasswordVerificationResult.Failed)
    {
        return Results.Redirect("/login?error=1");
    }

    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new(ClaimTypes.Name, user.Username),
        new("DisplayName", user.Name),
        new(ClaimTypes.Role, user.Role.ToString())
    };
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

    return Results.Redirect("/");
}).DisableAntiforgery();

app.MapGet("/files/{id:int}", async (int id, bool? download, DocsService docs) =>
{
    var file = await docs.GetFileAsync(id);
    if (file is null) return Results.NotFound();

    var (doc, data) = file.Value;
    var name = Path.GetFileName(doc.FileName);
    return download == true || !doc.IsPdf
        ? Results.File(data, doc.ContentType, name)
        : Results.File(data, doc.ContentType);
}).RequireAuthorization();

app.MapPost("/Account/Logout", async (HttpContext http) =>
{
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery();

app.MapGet("/health", () => Results.Ok("ok")).AllowAnonymous();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();