using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using MobiBoxLite.API.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.WebUtilities;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[EnableCors(ServiceHttpConfiguration.CheckoutCorsPolicy)]
[Route("api/checkout")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CheckoutController(ICheckoutManager manager, IDataProtectionProvider protection,
    IConfiguration configuration, IWebHostEnvironment environment) : Controller
{
    private const string CookieName = "MobiBox.Checkout";
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(24);
    private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("checkout.session.v1")
        .ToTimeLimitedDataProtector();

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!Request.IsHttps && !IsLocalDevelopment())
        {
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
            return;
        }
        var origin = Request.Headers.Origin.ToString();
        var allowed = configuration.GetSection("Cors:FrontendOrigins").Get<string[]>() ?? ["http://localhost:3000"];
        var sameOrigin = $"{Request.Scheme}://{Request.Host}";
        if (origin.Length > 0 && !string.Equals(origin, sameOrigin, StringComparison.OrdinalIgnoreCase)
            && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase))
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
    }

    [AllowAnonymous]
    [HttpGet("offers/{id:int}")]
    public async Task<ActionResult<CheckoutOffer>> Offer(int id, CancellationToken ct)
    {
        var offer = await manager.OfferAsync(id, ct);
        SessionSecret(create: true);
        return Ok(offer);
    }

    [AllowAnonymous]
    [HttpPost("start")]
    [Consumes("application/json")]
    public async Task<ActionResult<PendingCheckout>> Start([FromBody] StartCheckout input, CancellationToken ct) =>
        StatusCode(201, await manager.StartAsync(SessionSecret(create: true), RequestKey(), input, ct));

    [AllowAnonymous]
    [HttpPost("resend")]
    [Consumes("application/json")]
    public async Task<ActionResult<PendingCheckout>> Resend([FromBody] System.Text.Json.JsonElement body, CancellationToken ct)
    {
        if (body.ValueKind != System.Text.Json.JsonValueKind.Object) return BadRequest();
        return Ok(await manager.ResendAsync(SessionSecret(), ct));
    }

    [AllowAnonymous]
    [HttpPost("verify")]
    [Consumes("application/json")]
    public async Task<ActionResult<VerifiedCheckout>> Verify([FromBody] VerifyCheckout input, CancellationToken ct) =>
        Ok(await manager.VerifyAsync(SessionSecret(), RequestKey(), input, ct));

    [AllowAnonymous]
    [HttpGet("receipt")]
    public async Task<ActionResult<CheckoutReceipt>> Receipt(CancellationToken ct) =>
        Ok(await manager.ReceiptAsync(SessionSecret(), ct));

    [AllowAnonymous]
    [HttpGet("session")]
    public async Task<ActionResult<CheckoutSession>> Session(CancellationToken ct) =>
        Ok(await manager.SessionAsync(SessionSecret(), ct));

    [AllowAnonymous]
    [HttpDelete("session")]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        if (ReadSessionSecret() is byte[] secret)
            await manager.ResetAsync(secret, ct);

        Response.Cookies.Delete(CookieName, SessionCookieOptions());
        return NoContent();
    }

    private Guid RequestKey() => Guid.TryParseExact(Request.Headers["Idempotency-Key"], "D", out var key) && key != Guid.Empty
        ? key : throw new CheckoutException(400, "invalid_request_key", "Supply a UUID in Idempotency-Key.");

    private byte[] SessionSecret(bool create = false)
    {
        if (ReadSessionSecret() is byte[] existing)
            return existing;
        if (!create) throw CheckoutManager.Missing();
        var secret = RandomNumberGenerator.GetBytes(32);
        var options = SessionCookieOptions();
        options.MaxAge = SessionLifetime;
        Response.Cookies.Append(CookieName, protector.Protect(WebEncoders.Base64UrlEncode(secret), SessionLifetime), options);
        return secret;
    }

    private byte[]? ReadSessionSecret()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var cookie))
            return null;
        try
        {
            var secret = WebEncoders.Base64UrlDecode(protector.Unprotect(cookie));
            return secret.Length == 32 ? secret : null;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }

    private CookieOptions SessionCookieOptions() => new()
    {
        HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict,
        Path = "/api/checkout", IsEssential = true
    };

    private bool IsLocalDevelopment() => environment.IsDevelopment() && (Request.Host.Host == "localhost"
        || System.Net.IPAddress.TryParse(Request.Host.Host, out var ip) && System.Net.IPAddress.IsLoopback(ip));
}
