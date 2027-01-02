using vEIDS.Api.Config;
using vEIDS.Api.Contracts;

namespace vEIDS.Api.Auth;

public static class AuthEndpoints
{
    public const string SessionCookie = "session";
    private const string StateCookie = "oauth_state";

    public static void MapAuthEndpoints(this RouteGroupBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Auth").AllowAnonymous();

        auth.MapGet("/login", Login).WithName("Login")
            .Produces(302).Produces<ErrorResponse>(503);
        auth.MapGet("/callback/vatsim", Callback).WithName("VatsimCallback").Produces(302);
        auth.MapGet("/session", GetSession).WithName("GetSession");
        auth.MapPost("/logout", Logout).WithName("Logout").Produces(204).Produces(403);
    }

    private static IResult Login(HttpResponse response, ApiOptions options, VatsimClient vatsim)
    {
        if (!options.VatsimConfigured)
            return Results.Json(new ErrorResponse("VATSIM Connect is not configured"), statusCode: 503);

        var state = Sessions.Nonce();
        var cookie = Cookie(options, VatsimClient.CallbackPath, TimeSpan.FromMinutes(10));
        response.Cookies.Append(StateCookie, state, cookie);
        return Results.Redirect(vatsim.LoginUrl(state));
    }

    private static async Task<IResult> Callback(
        HttpContext context, ApiOptions options, VatsimClient vatsim, Sessions sessions,
        ILogger<VatsimClient> logger, string? code, string? state)
    {
        var expected = context.Request.Cookies[StateCookie];
        var cookies = context.Response.Cookies;
        cookies.Delete(StateCookie, Cookie(options, VatsimClient.CallbackPath));

        var failure = options.DashboardUrl + "?error=login";
        if (!options.VatsimConfigured || string.IsNullOrEmpty(code) ||
            string.IsNullOrEmpty(state) || state != expected)
            return Results.Redirect(failure);

        try
        {
            var profile = await vatsim.GetProfile(code);
            var jwt = await sessions.Create(profile);
            cookies.Append(SessionCookie, jwt, Cookie(options, "/", Sessions.Lifetime));
            return Results.Redirect(options.DashboardUrl);
        }
        catch (Exception)
        {
            logger.LogWarning("VATSIM sign-in failed");
            return Results.Redirect(failure);
        }
    }

    private static async Task<SessionResponse> GetSession(
        HttpRequest request, ApiOptions options, Sessions sessions)
    {
        var user = await sessions.FindUser(request.Cookies[SessionCookie]);
        return new(user, options.VatsimConfigured);
    }

    private static async Task<IResult> Logout(HttpContext context, ApiOptions options, Sessions sessions)
    {
        var request = context.Request;
        if (!options.AllowedOrigins.Contains(request.Headers.Origin.ToString()))
            return Results.StatusCode(403);

        if (request.Cookies[SessionCookie] is { Length: > 0 } jwt)
            await sessions.Revoke(jwt);
        context.Response.Cookies.Delete(SessionCookie, Cookie(options, "/"));
        return Results.NoContent();
    }

    private static CookieOptions Cookie(ApiOptions options, string path, TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        Secure = options.UseSecureCookies,
        SameSite = SameSiteMode.Lax,
        Path = path,
        MaxAge = maxAge
    };
}
