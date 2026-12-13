using System.Security.Claims;
using BoardX.Configuration;
using BoardX.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;

namespace BoardX.Localization;

public static class UserPreferences
{
    public const string CalendarClaim = "Calendar";
    public const string ThemeClaim = "Theme";
    public const string DarkTheme = "dark";
    public const string LightTheme = "light";

    public static ClaimsPrincipal BuildPrincipal(User user, BoardXOptions options)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new("DisplayName", user.Name),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(CalendarClaim, (user.Calendar ?? options.DefaultCalendar).ToString()),
            new(ThemeClaim, NormalizeTheme(user.Theme))
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static CalendarType GetCalendar(ClaimsPrincipal principal, BoardXOptions options) =>
        Enum.TryParse<CalendarType>(principal.FindFirst(CalendarClaim)?.Value, out var calendar)
            ? calendar
            : options.DefaultCalendar;

    public static string GetTheme(ClaimsPrincipal? principal) => NormalizeTheme(principal?.FindFirst(ThemeClaim)?.Value);

    public static string NormalizeTheme(string? theme) => theme == LightTheme ? LightTheme : DarkTheme;

    public static void SetLanguageCookie(HttpResponse response, string language) =>
        response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });

    // Only redirect back inside this site, never to an address supplied by someone else.
    public static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
            ? returnUrl
            : "/";
}
