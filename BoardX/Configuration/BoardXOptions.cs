namespace BoardX.Configuration;

// Read straight from environment variables (BOARDX_*) so Docker users never need to touch appsettings.json.
public class BoardXOptions
{
    public string? AdminUsername { get; init; }
    public string? AdminPassword { get; init; }
    public bool AdminReset { get; init; }
    public string OrganizationName { get; init; } = "BoardX";
    public string DataPath { get; init; } = "App_Data";

    public string DatabasePath => Path.Combine(DataPath, "boardx.db");
    public string KeysPath => Path.Combine(DataPath, "keys");
    public string ConnectionString => $"Data Source={DatabasePath}";

    public static BoardXOptions FromConfiguration(IConfiguration config) => new()
    {
        AdminUsername = NullIfEmpty(config["BOARDX_ADMIN_USERNAME"]),
        AdminPassword = NullIfEmpty(config["BOARDX_ADMIN_PASSWORD"]),
        AdminReset = bool.TryParse(config["BOARDX_ADMIN_RESET"], out var reset) && reset,
        OrganizationName = NullIfEmpty(config["BOARDX_ORG_NAME"]) ?? "BoardX",
        DataPath = NullIfEmpty(config["BOARDX_DATA_PATH"]) ?? "App_Data"
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
