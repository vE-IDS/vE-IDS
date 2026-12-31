using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using vEIDS.Api.Config;
using vEIDS.Api.Contracts;
using vEIDS.Api.Data;

namespace vEIDS.Api.Auth;

public sealed class Sessions(AppDbContext db, ApiOptions options)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
    private const string Audience = "veids-api";
    private static readonly JsonWebTokenHandler TokenHandler = new();
    private readonly SymmetricSecurityKey _key = new(options.JwtSecretBytes);

    public static string Nonce() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string jwt) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(jwt)));

    public async Task<string> Create(User profile)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Cid == profile.Cid);
        if (user is null)
            user = db.Users.Add(profile).Entity;
        else
        {
            user.FirstName = profile.FirstName;
            user.LastName = profile.LastName;
            user.Email = profile.Email;
            user.Rating = profile.Rating;
            user.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();

        var now = DateTimeOffset.UtcNow;
        var expires = now + Lifetime;
        var jwt = Sign(user, now, expires);
        await Delete(db.Sessions.Where(s => s.Expires <= now));
        db.Sessions.Add(new() { Hash = Hash(jwt), UserId = user.Id, Expires = expires });
        await db.SaveChangesAsync();
        return jwt;
    }

    public async Task<UserDto?> FindUser(string? jwt)
    {
        if (string.IsNullOrEmpty(jwt) || await Validate(jwt) is not int id) return null;

        var hash = Hash(jwt);
        var now = DateTimeOffset.UtcNow;
        return await db.Sessions
            .Where(s => s.Hash == hash && s.UserId == id && s.Expires > now)
            .Select(s => s.User)
            .Select(u => new UserDto(u.Id, u.Cid, u.FirstName, u.LastName, u.Email, u.Rating))
            .FirstOrDefaultAsync();
    }

    public Task Revoke(string jwt)
    {
        var hash = Hash(jwt);
        return Delete(db.Sessions.Where(s => s.Hash == hash));
    }

    private async Task Delete(IQueryable<Session> sessions)
    {
        if (db.Database.IsRelational())
            await sessions.ExecuteDeleteAsync();
        else
        {
            // The in-memory test provider does not support bulk deletes.
            db.Sessions.RemoveRange(sessions);
            await db.SaveChangesAsync();
        }
    }

    private string Sign(User user, DateTimeOffset issuedAt, DateTimeOffset expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.ApiOrigin,
            Audience = Audience,
            IssuedAt = issuedAt.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Jti] = Nonce(),
                ["cid"] = user.Cid,
            },
            SigningCredentials = new(_key, SecurityAlgorithms.HmacSha256),
        };

        return TokenHandler.CreateToken(descriptor);
    }

    private async Task<int?> Validate(string jwt)
    {
        var validationParameters = new TokenValidationParameters
        {
            ValidIssuer = options.ApiOrigin,
            ValidAudience = Audience,
            IssuerSigningKey = _key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
        };

        var result = await TokenHandler.ValidateTokenAsync(jwt, validationParameters);
        if (!result.IsValid ||
            !result.Claims.TryGetValue(JwtRegisteredClaimNames.Sub, out var subObj) ||
            !result.Claims.TryGetValue(JwtRegisteredClaimNames.Jti, out var jtiObj) ||
            jtiObj is not string jti || string.IsNullOrEmpty(jti))
        {
            return null;
        }

        return int.TryParse(subObj?.ToString(), out var userId) ? userId : null;
    }
}
