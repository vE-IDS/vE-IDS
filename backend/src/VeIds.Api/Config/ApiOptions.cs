using System.Text;
using Npgsql;

namespace VeIds.Api.Config;

public sealed class ApiOptions
{
    public required string AppOrigin { get; init; }
    public string[] AdditionalOrigins { get; init; } = [];
    public string[] AllowedOrigins => new[] { AppOrigin }
        .Concat(AdditionalOrigins ?? [])
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    public required string ApiOrigin { get; init; }
    public required string DatabaseConnectionString { get; init; }
    public required byte[] JwtSecretBytes { get; init; }
    public string? VatsimAuthUrl { get; init; }
    public string? VatsimClientId { get; init; }
    public string? VatsimClientSecret { get; init; }

    public bool VatsimConfigured =>
        !string.IsNullOrEmpty(VatsimAuthUrl) &&
        !string.IsNullOrEmpty(VatsimClientId) &&
        !string.IsNullOrEmpty(VatsimClientSecret);

    public bool UseSecureCookies => ApiOrigin.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public string DashboardUrl => AppOrigin + "/dashboard";

    public static ApiOptions FromConfiguration(IConfiguration config)
    {
        var appOrigin = NormalizeOrigin(config["APP_ORIGIN"], "http://localhost:3000");
        var apiOrigin = NormalizeOrigin(config["API_ORIGIN"], "http://localhost:3001");

        var rawDatabaseUrl = config["DATABASE_URL"];
        if (string.IsNullOrWhiteSpace(rawDatabaseUrl))
            throw new InvalidOperationException("DATABASE_URL is not set");

        var jwtSecret = config["JWT_SECRET"] ?? string.Empty;
        var jwtSecretBytes = Encoding.UTF8.GetBytes(jwtSecret);
        if (jwtSecretBytes.Length < 32)
            throw new InvalidOperationException("Set JWT_SECRET to at least 32 random bytes");

        return new ApiOptions
        {
            AppOrigin = appOrigin,
            AdditionalOrigins = (config["CORS_ORIGINS"] ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(origin => NormalizeOrigin(origin, appOrigin))
                .Concat(LocalAliases(appOrigin))
                .ToArray(),
            ApiOrigin = apiOrigin,
            DatabaseConnectionString = ToNpgsqlConnectionString(rawDatabaseUrl),
            JwtSecretBytes = jwtSecretBytes,
            VatsimAuthUrl = NullIfEmpty(config["VATSIM_AUTH_URL"])?.TrimEnd('/'),
            VatsimClientId = NullIfEmpty(config["VATSIM_CLIENT_ID"]),
            VatsimClientSecret = NullIfEmpty(config["VATSIM_CLIENT_SECRET"]),
        };
    }

    public static string ToNpgsqlConnectionString(string raw)
    {
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        var uri = new Uri(raw);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            builder.Username = Uri.UnescapeDataString(parts[0]);
            if (parts.Length == 2)
                builder.Password = Uri.UnescapeDataString(parts[1]);
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var value = kv.Length == 2 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
                if (key == "sslmode" && Enum.TryParse<SslMode>(value, ignoreCase: true, out var sslMode))
                    builder.SslMode = sslMode;
            }
        }

        return builder.ConnectionString;
    }

    private static IEnumerable<string> LocalAliases(string appOrigin)
    {
        var uri = new Uri(appOrigin);
        if (uri.Host is "localhost" or "127.0.0.1")
        {
            var alias = new UriBuilder(uri) { Host = uri.Host == "localhost" ? "127.0.0.1" : "localhost" };
            yield return alias.Uri.GetLeftPart(UriPartial.Authority);
        }
    }

    private static string NormalizeOrigin(string? value, string fallback)
    {
        var uri = new Uri(string.IsNullOrWhiteSpace(value) ? fallback : value);
        return uri.GetLeftPart(UriPartial.Authority);
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
