using System.Buffers.Text;
using System.Data;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence;
using static SessionHttp;

var clock = new CheckClock();
await StaffAuthCheckHost.RunAsync(5, async (services, client, adminPassword) =>
{
    var api = new SessionHttp(client);
    const string admin = "bootstrap@example.test";
    const string email = "sessions@example.test";
    var password = "Aa1" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
    var userId = Guid.NewGuid();
    using var fixture = services.CreateScope();
    var db = fixture.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
    var users = fixture.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var staff = new ApplicationUser { Id = userId, UserName = userId.ToString("N"), Email = email, FullName = "Session Test" };
    Require((await users.CreateAsync(staff, password)).Succeeded && (await users.AddToRoleAsync(staff, StaffRoles.Editor)).Succeeded,
        "Failed to create the restricted Identity fixture.");

    async Task SetEnabled(bool enabled)
    {
        using var write = services.CreateScope();
        var manager = write.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var target = (await manager.FindByIdAsync(userId.ToString()))!;
        target.IsEnabled = enabled;
        Require((await manager.UpdateAsync(target)).Succeeded, "Identity status update failed.");
    }
    async Task ReplaceRole(string from, string to)
    {
        using var write = services.CreateScope();
        var context = write.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
        var manager = write.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var target = await context.Users.FromSql($"SELECT * FROM AspNetUsers WHERE Id = {userId} FOR UPDATE").SingleAsync();
        Require((await manager.RemoveFromRoleAsync(target, from)).Succeeded && (await manager.AddToRoleAsync(target, to)).Succeeded,
            "Identity role replacement failed.");
        await tx.CommitAsync();
    }
    IQueryable<StaffRefreshToken> Family(Guid sid) => db.StaffRefreshTokens.AsNoTracking().Where(t => t.SessionId == sid);

    var start = await api.Login(admin, adminPassword);
    var stored = await Family(start.Id).SingleAsync();
    Require(stored.TokenDigest.SequenceEqual(SHA256.HashData(Base64Url.DecodeFromChars(start.Cookie)))
        && stored.Generation == 0 && stored.ExpiresAtUtc - stored.IssuedAtUtc == TimeSpan.FromDays(7)
        && stored.ExpiresAtUtc == start.Expires.UtcDateTime, "Login digest, generation or expiry did not match the cookie.");
    await api.Rejected(null);
    await api.Rejected("malformed");
    await api.Rejected(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)));
    foreach (var origin in new string?[] { null, "null", "http://localhost:3015" })
    {
        await api.Rejected(start.Cookie, HttpStatusCode.Forbidden, origin);
        using var logout = await api.Send(HttpMethod.Post, "/api/auth/logout", start.Cookie, start.Access.AccessToken, origin: origin);
        using var login = await api.Send(HttpMethod.Post, "/api/auth/login", body: new { email = admin, password = adminPassword }, origin: origin);
        Require(logout.StatusCode == HttpStatusCode.Forbidden && login.StatusCode == HttpStatusCode.Forbidden
            && !logout.Headers.Contains("Set-Cookie") && !login.Headers.Contains("Set-Cookie"), "Untrusted origin changed a session.");
    }
    using (var unsigned = await api.Send(HttpMethod.Post, "/api/auth/logout", start.Cookie))
        Require(unsigned.StatusCode == HttpStatusCode.Unauthorized && !unsigned.Headers.Contains("Set-Cookie"), "Logout requires an access JWT.");

    var competing = await Task.WhenAll(api.Refresh(start.Cookie), api.Refresh(start.Cookie));
    Session winner;
    try
    {
        Require(competing.Count(r => r.StatusCode == HttpStatusCode.OK) == 1 && competing.Count(r =>
            r.StatusCode == HttpStatusCode.Unauthorized && !r.Headers.Contains("Set-Cookie")) == 1,
            "Two presentations of the same cookie must have exactly one winner.");
        winner = await SessionHttp.ReadSession(competing.Single(r => r.IsSuccessStatusCode));
    }
    finally { foreach (var reply in competing) reply.Dispose(); }
    Require(await Family(start.Id).CountAsync() == 2 && await Family(start.Id).CountAsync(t => t.ConsumedAtUtc != null) == 1,
        "Expected one consumed predecessor and one successor.");
    await api.Rejected(start.Cookie);
    var current = await api.Rotate(winner);
    var otherDevice = await api.Login(admin, adminPassword);
    var racingRefresh = api.Refresh(current.Cookie);
    await Task.WhenAll(racingRefresh, api.Logout(start, current.Cookie));
    using (var reply = await racingRefresh)
    {
        if (reply.IsSuccessStatusCode) await api.Rejected((await SessionHttp.ReadSession(reply)).Cookie);
        else Require(reply.StatusCode == HttpStatusCode.Unauthorized && !reply.Headers.Contains("Set-Cookie"), "Unexpected logout race result.");
    }
    await api.Rejected(current.Cookie);
    await api.Logout(start, null);
    Require(!await Family(start.Id).AnyAsync(t => t.RevokedAtUtc == null && t.ConsumedAtUtc == null), "Logout left a live successor.");
    await api.Rotate(otherDevice);
    Console.WriteLine("PASS MySQL digest and cookie scope, CSRF, one rotation winner, replay rejection, logout race and device isolation.");

    var aging = await api.Login(admin, adminPassword);
    clock.Fixed = aging.Expires.AddDays(-1);
    var extended = await api.Rotate(aging);
    Require(extended.Expires == aging.Expires.AddDays(6), "Rotation did not start a new seven-day window.");
    clock.Fixed = extended.Expires;
    await api.Rejected(extended.Cookie);
    clock.Fixed = null;
    var restricted = await api.Rotate(await api.Login(email, password));
    Require(restricted.Access.User.MustChangePassword, "Refresh removed the first-login restriction.");
    using (var denied = await api.Send(HttpMethod.Get, "/api/services", bearer: restricted.Access.AccessToken))
        Require(denied.StatusCode == HttpStatusCode.Forbidden, "Restricted refresh granted staff access.");
    var second = await api.Login(email, password);
    var next = "Aa1" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
    using (var untrusted = await api.Send(HttpMethod.Post, "/api/auth/change-password", restricted.Cookie, restricted.Access.AccessToken,
        new ChangePasswordRequest(password, next), "http://localhost:3015"))
        Require(untrusted.StatusCode == HttpStatusCode.Forbidden && !untrusted.Headers.Contains("Set-Cookie"), "CSRF password change accepted.");
    using (var changed = await api.Send(HttpMethod.Post, "/api/auth/change-password", restricted.Cookie, restricted.Access.AccessToken,
        new ChangePasswordRequest(password, next)))
        Require(changed.StatusCode == HttpStatusCode.NoContent, "Password change failed.");
    await api.Rejected(restricted.Cookie);
    await api.Rejected(second.Cookie);
    Console.WriteLine("PASS rolling seven-day expiry, exact expiry boundary, restricted refresh and all-device password-change revocation.");

    // Backdate issuance to observe the actual JWT validator cross the 15-minute boundary during this check.
    clock.Fixed = DateTimeOffset.UtcNow.AddMinutes(-15).AddSeconds(12);
    var oldRole = await api.Login(email, next);
    var untouched = await api.Login(email, next);
    clock.Fixed = null;
    await ReplaceRole(StaffRoles.Editor, StaffRoles.Viewer);
    var newRole = await api.Rotate(oldRole);
    Require(newRole.Access.User.Role == StaffRoles.Viewer && !newRole.Access.User.MustChangePassword, "Refresh used stale account state.");
    await api.Me(oldRole, StaffRoles.Editor);
    using (var permitted = await api.Send(HttpMethod.Post, "/api/services", bearer: oldRole.Access.AccessToken, body: new { }))
    using (var forbidden = await api.Send(HttpMethod.Post, "/api/services", bearer: newRole.Access.AccessToken, body: new { }))
        Require(permitted.StatusCode == HttpStatusCode.BadRequest && forbidden.StatusCode == HttpStatusCode.Forbidden,
            "Role permissions did not follow the access-token snapshot.");
    var rotating = api.Refresh(newRole.Cookie);
    await Task.WhenAll(rotating, SetEnabled(false));
    using (var reply = await rotating)
    {
        if (reply.IsSuccessStatusCode) await api.Rejected((await SessionHttp.ReadSession(reply)).Cookie);
        else Require(reply.StatusCode == HttpStatusCode.Unauthorized && !reply.Headers.Contains("Set-Cookie"), "Unexpected disable race result.");
    }
    await api.Me(oldRole, StaffRoles.Editor);
    await api.Me(newRole, StaffRoles.Viewer);
    using (var blocked = await api.Send(HttpMethod.Post, "/api/auth/login", body: new { email, password = next }))
        Require(blocked.StatusCode == HttpStatusCode.Unauthorized, "Disabled staff signed in.");
    Require(!await db.StaffRefreshTokens.AnyAsync(t => t.UserId == userId && t.ConsumedAtUtc == null && t.RevokedAtUtc == null),
        "Disabling the account left an outstanding credential.");
    await SetEnabled(true);
    await api.Rejected(untouched.Cookie);
    await api.Rejected(newRole.Cookie);
    await api.Login(email, next);
    var untilExpiry = oldRole.Access.ExpiresAt - DateTimeOffset.UtcNow;
    if (untilExpiry > TimeSpan.Zero) await Task.Delay(untilExpiry + TimeSpan.FromMilliseconds(100));
    using (var expired = await api.Send(HttpMethod.Get, "/api/auth/me", bearer: oldRole.Access.AccessToken))
        Require(expired.StatusCode == HttpStatusCode.Unauthorized, "Pre-change JWT survived expiry.");
    Console.WriteLine("PASS current role on refresh, disable versus rotation, permanent revocation after re-enable and access JWT lifetime.");

    await BrowserCheck.RunAsync(client.BaseAddress!, admin, adminPassword);
}, collection => collection.AddKeyedSingleton<TimeProvider>("StaffAuth", clock));

internal sealed class CheckClock : TimeProvider
{
    internal DateTimeOffset? Fixed { get; set; }
    public override DateTimeOffset GetUtcNow() => Fixed ?? DateTimeOffset.UtcNow;
}
