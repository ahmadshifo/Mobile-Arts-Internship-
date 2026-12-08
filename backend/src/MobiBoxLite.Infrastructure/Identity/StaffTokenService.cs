using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;

namespace MobiBoxLite.Infrastructure.Identity;

public static class StaffJwtClaims
{
    public const string Role = "role";
    public const string MustChangePassword = "must_change_password";
}

internal sealed class StaffTokenService(StaffJwtSettings settings) : ITokenService
{
    private readonly JsonWebTokenHandler handler = new();
    private readonly SigningCredentials signing = new(settings.SigningKey, SecurityAlgorithms.HmacSha256);

    public AccessSession IssueAccessToken(StaffProfile user, Guid sessionId, DateTimeOffset issuedAt)
    {
        // JWT dates have whole-second precision. The response states the same expiry as the token.
        var issued = DateTimeOffset.FromUnixTimeSeconds(issuedAt.ToUnixTimeSeconds());
        var expires = issued + settings.AccessLifetime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer, Audience = settings.Audience, TokenType = "at+jwt",
            IssuedAt = issued.UtcDateTime, NotBefore = issued.UtcDateTime, Expires = expires.UtcDateTime,
            SigningCredentials = signing,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString(), ["sid"] = sessionId.ToString(), ["jti"] = Guid.NewGuid().ToString(),
                ["email"] = user.Email, ["name"] = user.FullName, [StaffJwtClaims.Role] = user.Role,
                [StaffJwtClaims.MustChangePassword] = user.MustChangePassword
            }
        };
        return new AccessSession(handler.CreateToken(descriptor), expires, user);
    }
}
