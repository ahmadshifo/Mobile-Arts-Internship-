using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace MobiBoxLite.Infrastructure.Identity;

public sealed class StaffJwtSettings
{
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required TimeSpan AccessLifetime { get; init; }
    public required TimeSpan RefreshLifetime { get; init; }
    public required SymmetricSecurityKey SigningKey { get; init; }

    internal static StaffJwtSettings Load(IConfiguration configuration)
    {
        var jwt = configuration.GetSection("Jwt");
        var issuer = jwt["Issuer"];
        var audience = jwt["Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Configure Jwt:Issuer and Jwt:Audience for staff access tokens.");
        if (!int.TryParse(jwt["AccessTokenMinutes"], out var minutes) || minutes != 15)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be 15.");
        if (!int.TryParse(jwt["RefreshTokenDays"], out var days) || days != 7)
            throw new InvalidOperationException("Jwt:RefreshTokenDays must be 7.");

        const string keyError = "Configure Jwt:SigningKey with at least 32 random bytes encoded as base64.";
        byte[] key;
        try
        {
            key = Convert.FromBase64String(jwt["SigningKey"] ?? string.Empty);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(keyError);
        }
        if (key.Length < 32)
            throw new InvalidOperationException(keyError);

        return new StaffJwtSettings
        {
            Issuer = issuer, Audience = audience, AccessLifetime = TimeSpan.FromMinutes(minutes),
            RefreshLifetime = TimeSpan.FromDays(days), SigningKey = new SymmetricSecurityKey(key)
        };
    }
}
