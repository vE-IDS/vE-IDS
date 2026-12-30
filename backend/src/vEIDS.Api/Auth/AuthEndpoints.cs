using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using vEIDS.Api.Config;
using vEIDS.Api.Contracts;
using vEIDS.Api.Data;

namespace vEIDS.Api.Auth;

public static partial class AuthEndpoints
{
    private const string CallbackPath = "/api/auth/callback/vatsim";
    private const string Audience = "veids-api";
    private const string SessionCookieName = "session";
    private const string OAuthStateCookieName = "oauth_state";
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan OAuthStateLifetime = TimeSpan.FromMinutes(10);
    private static readonly JsonWebTokenHandler TokenHandler = new();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex DigitsOnlyRegex();

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapGet("/login", (HttpResponse response, ApiOptions options) =>
        {
            if (!options.VatsimConfigured)
                return Results.Json(new ErrorResponse("VATSIM Connect is not configured"), statusCode: StatusCodes.Status503ServiceUnavailable);

            var state = RandomBase64Url();
            response.Cookies.Append(OAuthStateCookieName, state, BuildCookieOptions(options, CallbackPath, OAuthStateLifetime));

            var redirectUri = options.ApiOrigin + CallbackPath;
            var query = new Dictionary<string, string?>
            {
                ["client_id"] = options.VatsimClientId,
                ["redirect_uri"] = redirectUri,
                ["state"] = state,
                ["response_type"] = "code",
                ["scope"] = "full_name email vatsim_details country",
            };

            var authorizeUrl = $"{options.VatsimAuthUrl}/oauth/authorize{QueryString.Create(query)}";
            return Results.Redirect(authorizeUrl);
        })
        .WithName("Login")
        .Produces(StatusCodes.Status302Found)
        .Produces<ErrorResponse>(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/callback/vatsim", async (
            HttpRequest request,
            HttpResponse response,
            ApiOptions options,
            IHttpClientFactory httpClientFactory,
            AppDbContext db,
            ILoggerFactory loggerFactory,
            string? code,
            string? state) =>
        {
            var logger = loggerFactory.CreateLogger("vEIDS.Api.Auth");
            var stateCookieOptions = BuildCookieOptions(options, CallbackPath);
            var expectedState = request.Cookies[OAuthStateCookieName];
            response.Cookies.Delete(OAuthStateCookieName, stateCookieOptions);

            if (!options.VatsimConfigured ||
                string.IsNullOrEmpty(state) ||
                !string.Equals(state, expectedState, StringComparison.Ordinal) ||
                string.IsNullOrEmpty(code))
            {
                return Results.Redirect(options.DashboardUrl + "?error=login");
            }

            try
            {
                var client = httpClientFactory.CreateClient("vatsim");
                var redirectUri = options.ApiOrigin + CallbackPath;

                using var tokenContent = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = options.VatsimClientId!,
                    ["client_secret"] = options.VatsimClientSecret!,
                    ["redirect_uri"] = redirectUri,
                    ["code"] = code,
                    ["grant_type"] = "authorization_code",
                });

                using var tokenResponse = await client.PostAsync(options.VatsimAuthUrl + "/oauth/token", tokenContent)
                    .ConfigureAwait(false);
                if (!tokenResponse.IsSuccessStatusCode)
                    throw new InvalidOperationException("Token exchange failed");

                using var tokenStream = await tokenResponse.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var tokenDoc = await JsonDocument.ParseAsync(tokenStream).ConfigureAwait(false);
                if (!tokenDoc.RootElement.TryGetProperty("access_token", out var accessTokenProp) ||
                    accessTokenProp.ValueKind != JsonValueKind.String ||
                    string.IsNullOrEmpty(accessTokenProp.GetString()))
                {
                    throw new InvalidOperationException("Missing access token");
                }

                var accessToken = accessTokenProp.GetString()!;
                using var profileRequest = new HttpRequestMessage(HttpMethod.Get, options.VatsimAuthUrl + "/api/user");
                profileRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                using var profileResponse = await client.SendAsync(profileRequest).ConfigureAwait(false);
                if (!profileResponse.IsSuccessStatusCode)
                    throw new InvalidOperationException("Profile fetch failed");

                using var profileStream = await profileResponse.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var profileDoc = await JsonDocument.ParseAsync(profileStream).ConfigureAwait(false);
                var data = profileDoc.RootElement.GetProperty("data");

                var cid = data.GetProperty("cid").ValueKind switch
                {
                    JsonValueKind.Number => data.GetProperty("cid").GetRawText(),
                    JsonValueKind.String => data.GetProperty("cid").GetString() ?? string.Empty,
                    _ => string.Empty,
                };

                if (!DigitsOnlyRegex().IsMatch(cid))
                    throw new InvalidOperationException("Invalid CID");

                var personal = data.GetProperty("personal");
                var firstName = personal.GetProperty("name_first").GetString() ?? string.Empty;
                var lastName = personal.GetProperty("name_last").GetString() ?? string.Empty;
                var email = personal.GetProperty("email").GetString() ?? string.Empty;
                var rating = data.GetProperty("vatsim").GetProperty("rating").GetProperty("id").GetInt32();

                var user = await db.Users.FirstOrDefaultAsync(u => u.Cid == cid).ConfigureAwait(false);
                if (user is null)
                {
                    user = new User
                    {
                        Cid = cid,
                        FirstName = firstName,
                        LastName = lastName,
                        Email = email,
                        Rating = rating,
                    };
                    db.Users.Add(user);
                }
                else
                {
                    user.FirstName = firstName;
                    user.LastName = lastName;
                    user.Email = email;
                    user.Rating = rating;
                    user.updatedAt = DateTime.UtcNow;
                }

                await db.SaveChangesAsync().ConfigureAwait(false);

                var now = DateTimeOffset.UtcNow;
                var expires = now + SessionLifetime;
                var jwt = SignJwt(options, user, now, expires);

                if (db.Database.IsRelational())
                {
                    await db.Sessions.Where(s => s.Expires <= now).ExecuteDeleteAsync().ConfigureAwait(false);
                }
                else
                {
                    var expired = await db.Sessions.Where(s => s.Expires <= now).ToListAsync().ConfigureAwait(false);
                    db.Sessions.RemoveRange(expired);
                }

                db.Sessions.Add(new Session
                {
                    Hash = Sha256Hex(jwt),
                    UserId = user.Id,
                    Expires = expires,
                });
                await db.SaveChangesAsync().ConfigureAwait(false);

                response.Cookies.Append(SessionCookieName, jwt, BuildCookieOptions(options, "/", SessionLifetime));
                return Results.Redirect(options.DashboardUrl);
            }
            catch (Exception)
            {
                logger.LogWarning("VATSIM sign-in failed");
                return Results.Redirect(options.DashboardUrl + "?error=login");
            }
        })
        .WithName("VatsimCallback")
        .Produces(StatusCodes.Status302Found);

        group.MapGet("/session", async (HttpRequest request, ApiOptions options, AppDbContext db) =>
        {
            var configured = options.VatsimConfigured;
            var jwt = request.Cookies[SessionCookieName];
            if (string.IsNullOrEmpty(jwt))
                return TypedResults.Ok(new SessionResponse(null, configured));

            var userId = await ValidateJwtAndGetUserIdAsync(options, jwt).ConfigureAwait(false);
            if (userId is null)
                return TypedResults.Ok(new SessionResponse(null, configured));

            var hash = Sha256Hex(jwt);
            var now = DateTimeOffset.UtcNow;
            var user = await db.Sessions
                .AsNoTracking()
                .Where(s => s.Hash == hash && s.UserId == userId.Value && s.Expires > now)
                .Select(s => new UserDto(
                    s.User.Id,
                    s.User.Cid,
                    s.User.FirstName,
                    s.User.LastName,
                    s.User.Email,
                    s.User.Rating))
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            return TypedResults.Ok(new SessionResponse(user, configured));
        })
        .WithName("GetSession");

        group.MapPost("/logout", async (HttpRequest request, HttpResponse response, ApiOptions options, AppDbContext db) =>
        {
            if (!options.AllowedOrigins.Contains(request.Headers.Origin.ToString(), StringComparer.Ordinal))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var jwt = request.Cookies[SessionCookieName];
            if (!string.IsNullOrEmpty(jwt))
            {
                var hash = Sha256Hex(jwt);
                if (db.Database.IsRelational())
                {
                    await db.Sessions.Where(s => s.Hash == hash).ExecuteDeleteAsync().ConfigureAwait(false);
                }
                else
                {
                    var existing = await db.Sessions.FirstOrDefaultAsync(s => s.Hash == hash).ConfigureAwait(false);
                    if (existing is not null)
                    {
                        db.Sessions.Remove(existing);
                        await db.SaveChangesAsync().ConfigureAwait(false);
                    }
                }
            }

            response.Cookies.Delete(SessionCookieName, BuildCookieOptions(options, "/"));
            return Results.NoContent();
        })
        .WithName("Logout")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }

    private static string SignJwt(ApiOptions options, User user, DateTimeOffset issuedAt, DateTimeOffset expires)
    {
        var key = new SymmetricSecurityKey(options.JwtSecretBytes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.ApiOrigin,
            Audience = Audience,
            IssuedAt = issuedAt.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Jti] = RandomBase64Url(),
                ["cid"] = user.Cid,
            },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };

        return TokenHandler.CreateToken(descriptor);
    }

    private static async Task<int?> ValidateJwtAndGetUserIdAsync(ApiOptions options, string jwt)
    {
        var validationParameters = new TokenValidationParameters
        {
            ValidIssuer = options.ApiOrigin,
            ValidAudience = Audience,
            IssuerSigningKey = new SymmetricSecurityKey(options.JwtSecretBytes),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
        };

        var result = await TokenHandler.ValidateTokenAsync(jwt, validationParameters).ConfigureAwait(false);
        if (!result.IsValid ||
            !result.Claims.TryGetValue(JwtRegisteredClaimNames.Sub, out var subObj) ||
            !result.Claims.TryGetValue(JwtRegisteredClaimNames.Jti, out var jtiObj) ||
            jtiObj is not string jti || string.IsNullOrEmpty(jti))
        {
            return null;
        }

        return int.TryParse(subObj?.ToString(), out var userId) ? userId : null;
    }

    private static CookieOptions BuildCookieOptions(ApiOptions options, string path, TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        Secure = options.UseSecureCookies,
        SameSite = SameSiteMode.Lax,
        Path = path,
        MaxAge = maxAge,
    };

    private static string RandomBase64Url()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64Url.EncodeToString(bytes);
    }

    private static string Sha256Hex(string value)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes(value), hash);
        return Convert.ToHexStringLower(hash);
    }
}
