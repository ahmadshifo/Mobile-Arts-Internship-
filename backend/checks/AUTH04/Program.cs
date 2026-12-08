using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Infrastructure;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence;

await StaffAuthCheckHost.RunAsync(4, async (services, client, bootstrapPassword) =>
{
    client.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");
    using var fixture = services.CreateScope();
    var db = fixture.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
    var users = fixture.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    const string email = "first-login@example.test";
    var initial = NewPassword();
    var next = NewPassword();
    var id = Guid.NewGuid();
    var account = new ApplicationUser { Id = id, Email = email, UserName = id.ToString("N"), FullName = "First Login" };
    Check((await users.CreateAsync(account, initial)).Succeeded && (await users.AddToRoleAsync(account, StaffRoles.Admin)).Succeeded,
        "Identity could not create the restricted staff fixture.");
    var row = db.Users.AsNoTracking().Where(user => user.Id == id);
    var otherId = (await users.FindByEmailAsync("bootstrap@example.test"))!.Id;

    async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? token = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }
    Task<HttpResponseMessage> Login(string address, string password) =>
        Send(HttpMethod.Post, "/api/auth/login", new { email = address, password });
    async Task<string> FailedLogin(string address, string password)
    {
        using var response = await Login(address, password);
        Check(response.StatusCode == HttpStatusCode.Unauthorized, "Expected a 401 credential failure.");
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Check(json.RootElement.GetProperty("detail").GetString() == "Invalid email or password.", "Wrong public login error.");
        return body;
    }
    async Task<AccessSession> SignIn(string address, string password)
    {
        using var response = await Login(address, password);
        Check(response.StatusCode == HttpStatusCode.OK, "Expected a successful login.");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Check(Fields(json) == "accessToken,expiresAt,user", "Unexpected login response fields.");
        Check(Fields(json.GetProperty("user")) == "email,fullName,id,mustChangePassword,role", "Unexpected profile fields.");
        return json.Deserialize<AccessSession>(JsonSerializerOptions.Web)!;
    }
    async Task<StaffProfile> Me(string token)
    {
        using var response = await Send(HttpMethod.Get, "/api/auth/me", token: token);
        Check(response.StatusCode == HttpStatusCode.OK, "Expected a successful self profile.");
        return (await response.Content.ReadFromJsonAsync<StaffProfile>())!;
    }
    async Task Expect(HttpMethod method, string path, HttpStatusCode code, string? token = null, object? body = null)
    {
        using var response = await Send(method, path, body, token);
        Check(response.StatusCode == code, $"{method} {path} expected {(int)code}, received {(int)response.StatusCode}.");
    }

    await SignIn("bootstrap@example.test", bootstrapPassword);
    await Expect(HttpMethod.Get, "/api/auth/me", HttpStatusCode.Unauthorized);
    await Expect(HttpMethod.Get, "/api/services", HttpStatusCode.Unauthorized);
    await Expect(HttpMethod.Get, "/api/checkout/offers/1", HttpStatusCode.OK);
    var generic = await FailedLogin("unknown@example.test", initial);
    await row.ExecuteUpdateAsync(change => change.SetProperty(user => user.IsEnabled, false));
    Check(await FailedLogin(email, initial) == generic, "Disabled response differed.");
    await row.ExecuteUpdateAsync(change => change.SetProperty(user => user.IsEnabled, true));
    var failures = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => FailedLogin(email, next)));
    Check(failures.All(body => body == generic) && (await row.SingleAsync()).AccessFailedCount == 4, "Lost a failure before lockout.");
    var fifthAt = DateTimeOffset.UtcNow;
    Check(await FailedLogin(email, next) == generic && await FailedLogin(email, initial) == generic, "Locked response differed.");
    var locked = await row.SingleAsync();
    Check(locked.LockoutEnd >= fifthAt.AddMinutes(15).AddSeconds(-1) && locked.LockoutEnd <= DateTimeOffset.UtcNow.AddMinutes(15)
        && locked.LastLoginAtUtc is null, "Wrong lockout deadline or unsuccessful last login.");
    await row.ExecuteUpdateAsync(change => change.SetProperty(user => user.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-1)));
    Console.WriteLine("PASS identical credential failures, concurrent attempts, fifth-attempt lockout for 15 minutes, success-only last login.");

    var first = await SignIn(email.ToUpperInvariant(), initial);
    var jwt = new JsonWebToken(first.AccessToken);
    Check(first.User == new StaffProfile(id, email, account.FullName, StaffRoles.Admin, true) && await Me(first.AccessToken) == first.User,
        "Restricted login and /me must agree.");
    Check(jwt.ValidTo == first.ExpiresAt.UtcDateTime && jwt.ValidTo - jwt.IssuedAt == TimeSpan.FromMinutes(15)
        && (await row.SingleAsync()).LastLoginAtUtc >= fifthAt.UtcDateTime, "Wrong JWT or last login time.");
    foreach (var path in new[] { "/api/services", "/api/operators", "/api/subscriptions" })
        await Expect(HttpMethod.Get, path, HttpStatusCode.Forbidden, first.AccessToken);
    await Expect(HttpMethod.Post, "/api/services", HttpStatusCode.Forbidden, first.AccessToken, new { });
    await Expect(HttpMethod.Delete, "/api/services/1", HttpStatusCode.Forbidden, first.AccessToken);
    await Expect(HttpMethod.Post, "/api/subscriptions/1/unsubscribe", HttpStatusCode.Forbidden, first.AccessToken, new { });

    var accessTokens = fixture.ServiceProvider.GetRequiredService<ITokenService>();
    var expired = accessTokens.IssueAccessToken(first.User, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(-15).AddSeconds(-1));
    await Expect(HttpMethod.Get, "/api/auth/me", HttpStatusCode.Unauthorized, expired.AccessToken);
    var issuerConfig = fixture.ServiceProvider.GetRequiredService<IConfiguration>();
    foreach (var (key, value) in new[] { ("Issuer", "different-issuer"), ("Audience", "different-audience"),
        ("SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))) })
    {
        var different = new ConfigurationBuilder().AddConfiguration(issuerConfig)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:" + key] = value }).Build();
        using var provider = new ServiceCollection().AddSingleton<IConfiguration>(different)
            .AddInfrastructure(issuerConfig.GetConnectionString("MobiBox")!).BuildServiceProvider();
        var untrusted = provider.GetRequiredService<ITokenService>().IssueAccessToken(first.User, Guid.NewGuid(), DateTimeOffset.UtcNow);
        await Expect(HttpMethod.Get, "/api/auth/me", HttpStatusCode.Unauthorized, untrusted.AccessToken);
    }
    Console.WriteLine("PASS login and /me contracts, first-login guards, public Checkout, signature, issuer, audience and zero-skew expiry.");

    const string changePath = "/api/auth/change-password";
    var unchanged = (await row.SingleAsync()).PasswordHash;
    foreach (var attempt in new[] { new ChangePasswordRequest(next, initial), new(initial, "weak"), new(initial, initial) })
        await Expect(HttpMethod.Post, changePath, HttpStatusCode.BadRequest, first.AccessToken, attempt);
    var afterFailure = await row.SingleAsync();
    Check(afterFailure.MustChangePassword && afterFailure.PasswordHash == unchanged
        && !await db.StaffRefreshTokens.AnyAsync(t => t.RevokedAtUtc != null), "Failed change mutated account or sessions.");
    using var change = new HttpRequestMessage(HttpMethod.Post, changePath)
    {
        Content = JsonContent.Create(new { currentPassword = initial, newPassword = next, userId = otherId })
    };
    change.Headers.Authorization = new AuthenticationHeaderValue("Bearer", first.AccessToken);
    change.Headers.Add("Cookie", "MobiBox.StaffRefresh=fixture");
    using var changed = await client.SendAsync(change);
    Check(changed.StatusCode == HttpStatusCode.NoContent && (await changed.Content.ReadAsByteArrayAsync()).Length == 0
        && changed.Headers.GetValues("Set-Cookie").Any(c => c.Contains("MobiBox.StaffRefresh=;") && c.Contains("path=/api/auth")),
        "Successful change must return 204 and clear the caller's cookie.");
    Check(!await row.Select(u => u.MustChangePassword).SingleAsync()
        && await db.StaffRefreshTokens.CountAsync(t => t.UserId == id && t.RevokedAtUtc != null) == 1
        && await db.StaffRefreshTokens.CountAsync(t => t.UserId == otherId && t.RevokedAtUtc == null) == 1,
        "Password change must unlock only the caller and revoke only their sessions.");
    await FailedLogin(email, initial);
    Check((await Me(first.AccessToken)).MustChangePassword, "Old bearer lost its restriction.");
    await Expect(HttpMethod.Get, "/api/services", HttpStatusCode.Forbidden, first.AccessToken);
    var full = await SignIn(email, next);
    Check(!full.User.MustChangePassword && await Me(full.AccessToken) == full.User && (await row.SingleAsync()).AccessFailedCount == 0,
        "Fresh sign-in must reset failures and return the unrestricted profile.");
    await Expect(HttpMethod.Get, "/api/services", HttpStatusCode.OK, full.AccessToken);
    await Expect(HttpMethod.Get, "/api/subscriptions", HttpStatusCode.OK, full.AccessToken);
    await SignIn("bootstrap@example.test", bootstrapPassword);
    Console.WriteLine("PASS password validation, caller-only change, refresh revocation, cookie clearing and fresh sign-in for full access.");
});

static string NewPassword() => "Aa1" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
static string Fields(JsonElement json) => string.Join(',', json.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}
