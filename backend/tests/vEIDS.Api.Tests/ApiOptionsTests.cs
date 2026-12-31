using Microsoft.Extensions.Configuration;
using Npgsql;
using vEIDS.Api.Config;
using Xunit;

namespace vEIDS.Api.Tests;

public class ApiOptionsTests
{
    private static ApiOptions Options(string database) => new(new ConfigurationManager
    {
        ["DATABASE_URL"] = database,
        ["JWT_SECRET"] = new string('x', 32),
        ["CORS_ORIGINS"] = " https://example.test/path, http://localhost:3000 "
    });

    [Fact]
    public void ParsesPostgresUrlWithEscapedCredentialsAndSslMode()
    {
        var options = Options("postgres://test%40user:a%3Ab@localhost:5433/veids?SSLMode=Require");
        var db = new NpgsqlConnectionStringBuilder(options.DatabaseConnectionString);
        Assert.Equal("test@user", db.Username);
        Assert.Equal("a:b", db.Password);
        Assert.Equal(5433, db.Port);
        Assert.Equal("veids", db.Database);
        Assert.Equal(SslMode.Require, db.SslMode);
    }

    [Fact]
    public void KeepsNativeConnectionStringsAndNormalizesOrigins()
    {
        const string connection = "Host=localhost;Database=veids";
        var options = Options(connection);
        Assert.Equal(connection, options.DatabaseConnectionString);
        Assert.Equivalent(new[] { "http://localhost:3000", "http://127.0.0.1:3000", "https://example.test" },
            options.AllowedOrigins, strict: true);
    }
}
