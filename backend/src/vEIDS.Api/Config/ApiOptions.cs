using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace vEIDS.Api.Config;

public sealed class ApiOptions
{
    public string AppOrigin { get; }
    public string ApiOrigin { get; }
    public string[] AllowedOrigins { get; }
    public string DatabaseConnectionString { get; }
    public byte[] JwtSecretBytes { get; }
    public string? VatsimAuthUrl { get; }
    public string? VatsimClientId { get; }
    public string? VatsimClientSecret { get; }

    public bool VatsimConfigured =>
        VatsimAuthUrl != null && VatsimClientId != null && VatsimClientSecret != null;
    public bool UseSecureCookies => ApiOrigin.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    public string DashboardUrl => AppOrigin + "/dashboard";

    public ApiOptions(IConfiguration config, bool generatingDocs = false)
    {
        string? Read(string key) => config[key]?.Trim() is { Length: > 0 } value ? value : null;

        AppOrigin = Origin(Read("APP_ORIGIN") ?? "http://localhost:3000");
        ApiOrigin = Origin(Read("API_ORIGIN") ?? "http://localhost:3001");
        AllowedOrigins = CorsOrigins(AppOrigin, config["CORS_ORIGINS"] ?? "");
        VatsimAuthUrl = Read("VATSIM_AUTH_URL")?.TrimEnd('/');
        VatsimClientId = Read("VATSIM_CLIENT_ID");
        VatsimClientSecret = Read("VATSIM_CLIENT_SECRET");

        var database = generatingDocs ? "Host=localhost;Database=unused" : Read("DATABASE_URL");
        if (database == null) throw new InvalidOperationException("DATABASE_URL is not set");
        DatabaseConnectionString = ConnectionString(database);
        JwtSecretBytes = generatingDocs ? new byte[32] : Encoding.UTF8.GetBytes(config["JWT_SECRET"] ?? "");
        if (JwtSecretBytes.Length < 32)
            throw new InvalidOperationException("Set JWT_SECRET to at least 32 random bytes");
    }

    private static string Origin(string url) => new Uri(url).GetLeftPart(UriPartial.Authority);

    private static string[] CorsOrigins(string app, string extra)
    {
        var origins = new HashSet<string> { app };
        var uri = new UriBuilder(app);
        if (uri.Host is "localhost" or "127.0.0.1")
        {
            uri.Host = uri.Host == "localhost" ? "127.0.0.1" : "localhost";
            origins.Add(uri.Uri.GetLeftPart(UriPartial.Authority));
        }

        const StringSplitOptions split = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        foreach (var url in extra.Split(',', split))
            origins.Add(Origin(url));
        return [.. origins];
    }

    private static string ConnectionString(string raw)
    {
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("postgres" or "postgresql"))
            return raw;

        var db = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/')
        };
        var credentials = uri.UserInfo.Split(':', 2);
        if (uri.UserInfo.Length > 0) db.Username = Uri.UnescapeDataString(credentials[0]);
        if (credentials.Length == 2) db.Password = Uri.UnescapeDataString(credentials[1]);

        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.TryGetValue("sslmode", out var mode) &&
            Enum.TryParse<SslMode>(mode.Last(), true, out var ssl))
            db.SslMode = ssl;
        return db.ConnectionString;
    }
}
