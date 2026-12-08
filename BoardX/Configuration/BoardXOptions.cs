using BoardX.Localization;
using BoardX.Models;

namespace BoardX.Configuration;

// Read straight from environment variables (BOARDX_*) so Docker users never need to touch appsettings.json.
public class BoardXOptions
{
    public string? AdminUsername { get; init; }
    public string? AdminPassword { get; init; }
    public bool AdminReset { get; init; }
    public string OrganizationName { get; init; } = "BoardX";
    public string DataPath { get; init; } = "App_Data";
    public string DefaultLanguage { get; init; } = AppCultures.English;
    public CalendarType DefaultCalendar { get; init; } = CalendarType.Gregorian;
    public bool HttpsRedirect { get; init; }
    public bool AllowInsecureTls { get; init; }

    public string DatabasePath => Path.Combine(DataPath, "boardx.db");
    public string KeysPath => Path.Combine(DataPath, "keys");
    public string ConnectionString => $"Data Source={DatabasePath}";

    public static BoardXOptions FromConfiguration(IConfiguration config) => new()
    {
        AdminUsername = NullIfEmpty(config["BOARDX_ADMIN_USERNAME"]),
        AdminPassword = NullIfEmpty(config["BOARDX_ADMIN_PASSWORD"]),
        AdminReset = IsTrue(config["BOARDX_ADMIN_RESET"]),
        OrganizationName = NullIfEmpty(config["BOARDX_ORG_NAME"]) ?? "BoardX",
        DataPath = NullIfEmpty(config["BOARDX_DATA_PATH"]) ?? "App_Data",
        DefaultLanguage = AppCultures.Normalize(config["BOARDX_DEFAULT_LANGUAGE"]) ?? AppCultures.English,
        DefaultCalendar = Enum.TryParse<CalendarType>(config["BOARDX_DEFAULT_CALENDAR"], true, out var calendar)
            ? calendar
            : CalendarType.Gregorian,
        HttpsRedirect = IsTrue(config["BOARDX_HTTPS_REDIRECT"]),
        AllowInsecureTls = IsTrue(config["BOARDX_ALLOW_INSECURE_TLS"])
    };

    private static bool IsTrue(string? value) => bool.TryParse(value, out var b) && b;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
