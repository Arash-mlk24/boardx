using System.Security.Claims;
using BoardX.Components;
using BoardX.Configuration;
using BoardX.Data;
using BoardX.Helpers;
using BoardX.Localization;
using BoardX.Models;
using BoardX.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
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
builder.Services.AddScoped<WorkLogService>();
builder.Services.AddScoped<AttachmentService>();
builder.Services.AddScoped<UserAdminService>();
builder.Services.AddScoped<BoardAdminService>();
builder.Services.AddScoped<SavedViewService>();
builder.Services.AddScoped<ItemPanelService>();
builder.Services.AddSingleton<AvatarCatalog>();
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
builder.Services.AddHostedService<DueReminderService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/";

    // The role lives in the cookie, so an admin changing it would only apply after the next sign-in.
    // Re-read it from the database on every request instead, and drop sessions of deleted users.
    options.Events.OnValidatePrincipal = async context =>
    {
        if (!int.TryParse(context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return;

        var dbFactory = context.HttpContext.RequestServices.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync();
        var role = await db.Users.Where(u => u.Id == userId && u.DeletedAt == null).Select(u => (UserRole?)u.Role).FirstOrDefaultAsync();
        if (role is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
            return;
        }

        if (context.Principal!.FindFirst(ClaimTypes.Role)?.Value == role.ToString()) return;

        var identity = new ClaimsIdentity(context.Principal.Claims.Where(c => c.Type != ClaimTypes.Role), context.Principal.Identity!.AuthenticationType);
        identity.AddClaim(new Claim(ClaimTypes.Role, role.ToString()!));
        context.ReplacePrincipal(new ClaimsPrincipal(identity));
        context.ShouldRenew = true;
    };
});

// One policy per permission, named after it: [Authorize(Policy = nameof(Permission.ManageBoards))].
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Enum.GetValues<Permission>())
    {
        options.AddPolicy(permission.ToString(), policy =>
            policy.RequireAssertion(context => RoleAccess.Can(RoleAccess.RoleOf(context.User), permission)));
    }
});

builder.Services.AddCascadingAuthenticationState();

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var cultures = AppCultures.Supported.Select(AppCultures.Create).ToList();
    options.DefaultRequestCulture = new RequestCulture(AppCultures.Create(boardX.DefaultLanguage));
    options.SupportedCultures = cultures;
    options.SupportedUICultures = cultures;
    // Only the explicit choice (cookie) counts; the browser's language must not override the server default.
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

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
app.UseRequestLocalization();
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

    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, UserPreferences.BuildPrincipal(user, boardX));
    if (user.Language is not null) UserPreferences.SetLanguageCookie(http.Response, user.Language);

    return Results.Redirect("/");
}).DisableAntiforgery();

app.MapPost("/Account/Preferences", async (
    [FromForm] string? language,
    [FromForm] string? calendar,
    [FromForm] string? theme,
    [FromForm] bool? showTour,
    [FromForm] string? returnUrl,
    HttpContext http,
    IDbContextFactory<AppDbContext> dbFactory) =>
{
    var userId = int.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    await using var db = await dbFactory.CreateDbContextAsync();
    var user = await db.Users.FindAsync(userId);
    if (user is null) return Results.Redirect("/login");

    user.Language = AppCultures.Normalize(language);
    user.Calendar = Enum.TryParse<CalendarType>(calendar, out var parsed) ? parsed : null;
    user.Theme = UserPreferences.NormalizeTheme(theme);
    if (showTour == true) user.HasSeenTour = false;
    await db.SaveChangesAsync();

    // Re-issue the login cookie so the new calendar claim applies immediately.
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, UserPreferences.BuildPrincipal(user, boardX));
    UserPreferences.SetLanguageCookie(http.Response, user.Language ?? boardX.DefaultLanguage);

    return Results.LocalRedirect(UserPreferences.SafeReturnUrl(returnUrl));
}).RequireAuthorization().DisableAntiforgery();

app.MapPost("/Account/Language", ([FromForm] string? language, [FromForm] string? returnUrl, HttpContext http) =>
{
    UserPreferences.SetLanguageCookie(http.Response, AppCultures.Normalize(language) ?? boardX.DefaultLanguage);
    return Results.LocalRedirect(UserPreferences.SafeReturnUrl(returnUrl));
}).DisableAntiforgery();

// Role and sharing rules apply to the download too. Only raster images are shown inline; everything else
// downloads, and nosniff stops a browser from treating an upload as another type.
app.MapGet("/attachments/{id:int}", async (int id, ClaimsPrincipal user, HttpContext http, AttachmentService attachments) =>
{
    if (!int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return Results.Unauthorized();
    var file = await attachments.GetFileAsync(id, userId);
    if (file is null) return Results.NotFound();

    var (attachment, data) = file.Value;
    http.Response.Headers["X-Content-Type-Options"] = "nosniff";
    http.Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; sandbox";
    return attachment.IsImage
        ? Results.File(data, attachment.ContentType)
        : Results.File(data, attachment.ContentType, attachment.FileName);
}).RequireAuthorization();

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

// GitLab/HamGit webhook, one URL per board. The shared secret arrives in X-Gitlab-Token.
app.MapPost("/integrations/gitlab/{boardId:int}", async (int boardId, HttpRequest request, KanbanService kanban, EncryptionService encryption) =>
{
    var stored = encryption.Decrypt(await kanban.GetGitLabSecretAsync(boardId) ?? "");
    var sent = request.Headers["X-Gitlab-Token"].ToString();
    if (string.IsNullOrEmpty(stored) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(stored), System.Text.Encoding.UTF8.GetBytes(sent)))
    {
        // A body keeps the status-code pages middleware from re-executing this as a page request.
        return Results.Json(new { error = "invalid token" }, statusCode: StatusCodes.Status401Unauthorized);
    }

    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    if (body.Length > 1_000_000) return Results.Json(new { error = "too large" }, statusCode: StatusCodes.Status413PayloadTooLarge);
    var ev = BoardX.Helpers.GitLabEvents.Parse(request.Headers["X-Gitlab-Event"].ToString(), body);
    if (ev is null) return Results.Ok(new { ignored = true });
    var items = await kanban.ApplyGitLabEventAsync(ev);
    return Results.Ok(new { items });
}).AllowAnonymous().DisableAntiforgery();

// Short item links (e.g. from GitLab's custom issue tracker setting): /i/BX-42 opens the item on its board.
app.MapGet("/i/{key}", async (string key, ClaimsPrincipal user, KanbanService kanban) =>
    int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) && await kanban.FindByKeyAsync(key, userId) is { } task
        ? Results.Redirect($"/board?board={task.BoardId}&item={task.Id}")
        : Results.Redirect("/board")).RequireAuthorization();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();