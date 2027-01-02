using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace vEIDS.Api.Auth;

/// <summary>Authenticates requests from the session cookie, honouring revoked sessions.</summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, Sessions sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var jwt = Request.Cookies[AuthEndpoints.SessionCookie];
        if (string.IsNullOrEmpty(jwt)) return AuthenticateResult.NoResult();

        var user = await sessions.FindUser(jwt);
        if (user is null) return AuthenticateResult.Fail("Invalid or expired session");

        var identity = new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, user.Id.ToString()), new("cid", user.Cid)], SchemeName);
        return AuthenticateResult.Success(new(new ClaimsPrincipal(identity), SchemeName));
    }
}
