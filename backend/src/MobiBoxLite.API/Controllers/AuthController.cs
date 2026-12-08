using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize(Policy = StaffAuthorization.SelfServicePolicy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(IAuthService auth, ICurrentUserService currentUser, IConfiguration configuration,
    IWebHostEnvironment environment)
    : ControllerBase
{
    private const string RefreshCookie = "MobiBox.StaffRefresh";

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<AccessSession>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccessSession>> Login(LoginRequest request, CancellationToken ct)
    {
        if (!IsTrustedRequest()) return Forbid();
        var session = await auth.LoginAsync(request, ct);
        if (session is null)
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized, Title = "Unauthorized", Detail = "Invalid email or password."
            });
        return WriteSession(session);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<AccessSession>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccessSession>> Refresh(CancellationToken ct)
    {
        if (!IsTrustedRequest()) return Forbid();
        var session = await auth.RefreshAsync(Request.Cookies[RefreshCookie], ct);
        if (session is null)
            return Unauthorized(new ProblemDetails { Status = StatusCodes.Status401Unauthorized, Title = "Unauthorized" });
        return WriteSession(session);
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (!IsTrustedRequest()) return Forbid();
        await auth.LogoutAsync(currentUser.User.Id, currentUser.SessionId, ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        return NoContent();
    }

    [HttpGet("me")]
    public ActionResult<StaffProfile> Me() => Ok(currentUser.User);

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        if (!IsTrustedRequest()) return Forbid();
        await auth.ChangePasswordAsync(currentUser.User.Id, request, ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        return NoContent();
    }

    private ActionResult<AccessSession> WriteSession(IssuedStaffSession session)
    {
        var options = CookieOptions();
        options.Expires = session.RefreshExpiresAt;
        Response.Cookies.Append(RefreshCookie, session.RefreshToken, options);
        return Ok(session.Access);
    }

    private static CookieOptions CookieOptions() => new()
    {
        Path = "/api/auth", Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict
    };

    private bool IsTrustedRequest()
    {
        var host = Request.Host.Host;
        var loopback = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || System.Net.IPAddress.TryParse(host, out var ip) && System.Net.IPAddress.IsLoopback(ip);
        if (!Request.IsHttps && !(environment.IsDevelopment() && loopback)) return false;
        var origin = Request.Headers.Origin;
        return origin.Count == 1 && !string.IsNullOrWhiteSpace(origin[0]) && origin[0] != "null"
            && ServiceHttpConfiguration.FrontendOrigins(configuration).Contains(origin[0], StringComparer.OrdinalIgnoreCase);
    }
}
