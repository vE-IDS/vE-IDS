using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using vEIDS.Api.Auth;
using vEIDS.Api.Data;
using Xunit;

namespace vEIDS.Api.Tests;

public sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    public int CallCount => Volatile.Read(ref _callCount);
    private int _callCount;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _callCount);
        return Task.FromResult(responder(request));
    }
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AppOrigin = "http://localhost:3000";
    public const string ApiOrigin = "http://localhost:3001";
    public const string CallbackPath = "/api/auth/callback/vatsim";
    public string JwtSecret { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private readonly string _dbName = "veids-tests-" + Guid.NewGuid().ToString("N");
    public Func<HttpRequestMessage, HttpResponseMessage> HttpResponder { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    public int UpstreamCallCount => _handler.CallCount;
    private readonly StubHttpMessageHandler _handler;

    public ApiFactory()
    {
        _handler = new StubHttpMessageHandler(req => HttpResponder(req));
        Environment.SetEnvironmentVariable("DATABASE_URL", "postgres://localhost/unused");
        Environment.SetEnvironmentVariable("APP_ORIGIN", AppOrigin);
        Environment.SetEnvironmentVariable("API_ORIGIN", ApiOrigin);
        Environment.SetEnvironmentVariable("JWT_SECRET", JwtSecret);
        Environment.SetEnvironmentVariable("VATSIM_AUTH_URL", "https://provider.invalid");
        Environment.SetEnvironmentVariable("VATSIM_CLIENT_ID", "local");
        Environment.SetEnvironmentVariable("VATSIM_CLIENT_SECRET", "test");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_dbName));

            services.Configure<HttpClientFactoryOptions>("upstream", options =>
                options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = _handler));
            services.Configure<HttpClientFactoryOptions>("vatsim", options =>
                options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = _handler));
        });
    }

    public async Task<string> CreateSession()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Sessions>().Create(new()
        {
            Cid = "123456", FirstName = "Test", LastName = "Pilot", Email = "test@example.org", Rating = 3,
        });
    }

    public HttpClient CreateNoRedirectClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
}

public sealed class ApiTests
{
    [Fact]
    public async Task RejectsInvalidOAuthStateForgedTokensAndCrossOriginLogout()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateNoRedirectClient();

        var callbackResponse = await client.GetAsync(ApiFactory.CallbackPath + "?state=bad&code=abc");
        Assert.Equal(HttpStatusCode.Redirect, callbackResponse.StatusCode);
        Assert.Equal(ApiFactory.AppOrigin + "/dashboard?error=login", callbackResponse.Headers.Location?.ToString());
        Assert.Equal("no-store", callbackResponse.Headers.CacheControl?.ToString());
        Assert.Equal("no-referrer", string.Join(",", callbackResponse.Headers.GetValues("Referrer-Policy")));

        using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        sessionRequest.Headers.Add("Cookie", "session=bad");
        var sessionResponse = await client.SendAsync(sessionRequest);
        var sessionJson = await sessionResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, sessionJson.GetProperty("user").ValueKind);
        Assert.True(sessionJson.GetProperty("configured").GetBoolean());

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("Origin", "https://other.invalid");
        var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.Forbidden, logoutResponse.StatusCode);
    }

    [Fact]
    public async Task FiltersSplitStationsAndCachesUpstreamData()
    {
        await using var factory = new ApiFactory();
        factory.HttpResponder = req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("vatsim.net"))
            {
                return JsonResponse(new
                {
                    atis = new[]
                    {
                        new { callsign = "KATL_A_ATIS", text_atis = new[] { "RWY 4" }, atis_code = "F" },
                        new { callsign = "KATL_D_ATIS", text_atis = new[] { "RWY 4" }, atis_code = "F" },
                        new { callsign = "KBOS_ATIS", text_atis = new[] { "RWY 4" }, atis_code = "F" },
                    },
                });
            }

            if (url.Contains("aviationapi"))
                return JsonResponse(new { airport_data = new { airport_name = "Atlanta" } });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("KATL 23012KT", Encoding.UTF8, "text/plain"),
            };
        };

        using var client = factory.CreateNoRedirectClient();

        var anonymous = await client.GetAsync("/api/atis/KATL");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var anonymousHub = await client.PostAsync("/hubs/atis/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousHub.StatusCode);

        var jwt = await factory.CreateSession();
        client.DefaultRequestHeaders.Add("Cookie", $"session={jwt}");
        var hub = await client.PostAsync("/hubs/atis/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.OK, hub.StatusCode);

        var invalid = await client.GetAsync("/api/atis/bad-id");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var first = await client.GetAsync("/api/atis/katl");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var json = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("KATL", json.GetProperty("icao").GetString());
        Assert.Equal(2, json.GetProperty("atisEntries").GetArrayLength());
        Assert.True(json.GetProperty("feedAvailable").GetBoolean());
        Assert.Equal("Atlanta", json.GetProperty("airportName").GetString());
        Assert.Equal("KATL 23012KT", json.GetProperty("metar").GetString());
        Assert.Equal("F", json.GetProperty("atisEntries")[0].GetProperty("atis_code").GetString());

        await client.GetAsync("/api/atis/KATL");
        Assert.Equal(3, factory.UpstreamCallCount);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<Sessions>().Revoke(jwt);
        var revoked = await client.GetAsync("/api/atis/KATL");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task VatsimCallbackIssuesLocalJwtThatLogoutRevokes()
    {
        await using var factory = new ApiFactory();
        factory.HttpResponder = req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.EndsWith("/oauth/token"))
                return JsonResponse(new { access_token = "provider-token" });

            Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
            Assert.Equal("provider-token", req.Headers.Authorization?.Parameter);

            return JsonResponse(new
            {
                data = new
                {
                    cid = 123456,
                    personal = new
                    {
                        name_first = "Test",
                        name_last = "Pilot",
                        email = "test@example.org",
                    },
                    vatsim = new { rating = new { id = 3 } },
                },
            });
        };

        using var client = factory.CreateNoRedirectClient();

        var loginResponse = await client.GetAsync("/api/auth/login");
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        var authorizeUri = loginResponse.Headers.Location!;
        var state = ExtractQueryParam(authorizeUri, "state");
        var redirectUri = ExtractQueryParam(authorizeUri, "redirect_uri");
        var stateCookie = ExtractCookieValue(loginResponse, "oauth_state");
        Assert.Equal(stateCookie, state);
        Assert.Equal(ApiFactory.ApiOrigin + ApiFactory.CallbackPath, redirectUri);

        using var callbackRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"{ApiFactory.CallbackPath}?state={Uri.EscapeDataString(state)}&code=ok");
        callbackRequest.Headers.Add("Cookie", $"oauth_state={state}");
        var callbackResponse = await client.SendAsync(callbackRequest);
        Assert.Equal(HttpStatusCode.Redirect, callbackResponse.StatusCode);
        Assert.Equal(ApiFactory.AppOrigin + "/dashboard", callbackResponse.Headers.Location?.ToString());

        var sessionSetCookie = callbackResponse.Headers.GetValues("Set-Cookie")
            .First(c => c.StartsWith("session=", StringComparison.Ordinal));
        Assert.Contains("httponly", sessionSetCookie, StringComparison.OrdinalIgnoreCase);
        var jwt = ExtractCookieValue(callbackResponse, "session");

        var handler = new JsonWebTokenHandler();
        var validated = await handler.ValidateTokenAsync(jwt, new TokenValidationParameters
        {
            ValidIssuer = ApiFactory.ApiOrigin,
            ValidAudience = "veids-api",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(factory.JwtSecret)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        });
        Assert.True(validated.IsValid);
        Assert.Equal("123456", validated.Claims["cid"].ToString());

        using var sessionBefore = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        sessionBefore.Headers.Add("Cookie", $"session={jwt}");
        var beforeJson = await (await client.SendAsync(sessionBefore)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, beforeJson.GetProperty("user").GetProperty("rating").GetInt32());

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("Origin", ApiFactory.AppOrigin);
        logoutRequest.Headers.Add("Cookie", $"session={jwt}");
        var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        using var sessionAfter = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        sessionAfter.Headers.Add("Cookie", $"session={jwt}");
        var afterJson = await (await client.SendAsync(sessionAfter)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, afterJson.GetProperty("user").ValueKind);
    }

    [Fact]
    public async Task CredentialedCorsIsRestrictedToFrontendOrigin()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateNoRedirectClient();

        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        allowedRequest.Headers.Add("Origin", ApiFactory.AppOrigin);
        var allowedResponse = await client.SendAsync(allowedRequest);
        Assert.Equal("true", string.Join(",", allowedResponse.Headers.GetValues("Access-Control-Allow-Credentials")));
        Assert.Equal(ApiFactory.AppOrigin, string.Join(",", allowedResponse.Headers.GetValues("Access-Control-Allow-Origin")));

        using var blockedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        blockedRequest.Headers.Add("Origin", "https://other.invalid");
        var blockedResponse = await client.SendAsync(blockedRequest);
        Assert.False(blockedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("/api/auth/session", "GET")]
    [InlineData("/hubs/atis/negotiate", "POST")]
    public async Task DevelopmentOriginSupportsCredentialedPreflight(string path, string method)
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateNoRedirectClient();
        const string origin = "http://127.0.0.1:3000";
        using var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "x-signalr-user-agent");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(origin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", response.Headers.GetValues("Access-Control-Allow-Credentials").Single());
    }

    private static HttpResponseMessage JsonResponse(object body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };

    private static string ExtractQueryParam(Uri uri, string name)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (Uri.UnescapeDataString(kv[0]) == name)
                return kv.Length == 2 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
        }
        throw new InvalidOperationException($"Missing query param {name}");
    }

    private static string ExtractCookieValue(HttpResponseMessage response, string name)
    {
        var prefix = name + "=";
        foreach (var header in response.Headers.GetValues("Set-Cookie"))
        {
            if (header.StartsWith(prefix, StringComparison.Ordinal))
                return header[prefix.Length..].Split(';', 2)[0];
        }
        throw new InvalidOperationException($"Missing cookie {name}");
    }
}
