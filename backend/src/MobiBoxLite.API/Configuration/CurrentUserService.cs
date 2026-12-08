using System.Security.Claims;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Infrastructure.Identity;

namespace MobiBoxLite.API.Configuration;

internal sealed record AuthenticatedStaff(StaffProfile User, Guid SessionId);

internal sealed class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
{
    private AuthenticatedStaff Session => accessor.HttpContext?.Features.Get<AuthenticatedStaff>()
        ?? throw new InvalidOperationException("This operation requires an authenticated staff user.");
    public StaffProfile User => Session.User;
    public Guid SessionId => Session.SessionId;

    internal static AuthenticatedStaff? ReadSession(ClaimsPrincipal principal)
    {
        var email = SingleClaim(principal, "email");
        var name = SingleClaim(principal, "name");
        var role = SingleClaim(principal, StaffJwtClaims.Role);
        if (!Guid.TryParse(SingleClaim(principal, "sub"), out var id) || id == Guid.Empty
            || !Guid.TryParse(SingleClaim(principal, "sid"), out var session) || session == Guid.Empty
            || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name) || !StaffRoles.IsKnown(role)
            || !bool.TryParse(SingleClaim(principal, StaffJwtClaims.MustChangePassword), out var restricted))
            return null;

        return new AuthenticatedStaff(new StaffProfile(id, email, name, role!, restricted), session);
    }

    private static string? SingleClaim(ClaimsPrincipal principal, string type)
    {
        var claims = principal.FindAll(type).Take(2).ToArray();
        return claims.Length == 1 ? claims[0].Value : null;
    }
}
