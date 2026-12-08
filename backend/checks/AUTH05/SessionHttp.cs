using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MobiBoxLite.Application.Contracts;

internal sealed class SessionHttp(HttpClient client)
{
    internal const string Origin = "http://localhost:3000";
    internal const string CookieName = "MobiBox.StaffRefresh";

    internal async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? cookie = null,
        string? bearer = null, object? body = null, string? origin = Origin)
    {
        using var request = new HttpRequestMessage(method, path);
        if (origin != null) request.Headers.Add("Origin", origin);
        if (cookie != null) request.Headers.Add("Cookie", CookieName + "=" + cookie);
        if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body != null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    internal async Task<Session> Login(string email, string password)
    {
        using var reply = await Send(HttpMethod.Post, "/api/auth/login", body: new { email, password });
        return await ReadSession(reply);
    }

    internal Task<HttpResponseMessage> Refresh(string? cookie, string? origin = Origin) =>
        Send(HttpMethod.Post, "/api/auth/refresh", cookie, origin: origin);

    internal async Task<Session> Rotate(Session current)
    {
        using var reply = await Refresh(current.Cookie);
        var replacement = await ReadSession(reply);
        Require(replacement.Cookie != current.Cookie && replacement.Access.AccessToken != current.Access.AccessToken
            && replacement.Id == current.Id, "Rotation must issue two new credentials in the same session.");
        return replacement;
    }

    internal async Task Rejected(string? cookie, HttpStatusCode expected = HttpStatusCode.Unauthorized, string? origin = Origin)
    {
        using var reply = await Refresh(cookie, origin);
        Require(reply.StatusCode == expected && !reply.Headers.Contains("Set-Cookie"), "Failed refresh changed the cookie or status.");
        if (!string.IsNullOrEmpty(cookie))
            Require(!(await reply.Content.ReadAsStringAsync()).Contains(cookie, StringComparison.Ordinal), "Response exposed a refresh credential.");
    }

    internal async Task Logout(Session session, string? cookie)
    {
        using var reply = await Send(HttpMethod.Post, "/api/auth/logout", cookie, session.Access.AccessToken);
        Require(reply.StatusCode == HttpStatusCode.NoContent && (await reply.Content.ReadAsByteArrayAsync()).Length == 0,
            "Logout must return an empty 204.");
        var deletion = ReadCookie(reply);
        Require(deletion.Value.Length == 0 && deletion.Expires < DateTimeOffset.UtcNow, "Logout did not expire the staff cookie.");
    }

    internal async Task Me(Session session, string expectedRole)
    {
        using var reply = await Send(HttpMethod.Get, "/api/auth/me", bearer: session.Access.AccessToken);
        Require(reply.IsSuccessStatusCode && (await reply.Content.ReadFromJsonAsync<StaffProfile>())?.Role == expectedRole,
            "Existing access token did not retain its role.");
    }

    internal static async Task<Session> ReadSession(HttpResponseMessage reply)
    {
        Require(reply.StatusCode == HttpStatusCode.OK, $"Expected session response 200, got {(int)reply.StatusCode}.");
        var cookie = ReadCookie(reply);
        var json = await reply.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var fields = doc.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);
        Require(fields.SequenceEqual(["accessToken", "expiresAt", "user"]) && cookie.Value.Length == 43
            && !json.Contains(cookie.Value.ToString(), StringComparison.Ordinal), "Unexpected session JSON or cookie.");
        var access = doc.RootElement.Deserialize<AccessSession>(JsonSerializerOptions.Web)!;
        var jwt = new JsonWebToken(access.AccessToken);
        Require(jwt.ValidTo == access.ExpiresAt.UtcDateTime && jwt.ValidTo - jwt.IssuedAt == TimeSpan.FromMinutes(15),
            "Access JWT lifetime changed.");
        return new Session(access, Guid.Parse(jwt.GetClaim("sid").Value), cookie.Value.ToString(), cookie.Expires!.Value);
    }

    private static SetCookieHeaderValue ReadCookie(HttpResponseMessage reply)
    {
        var cookie = SetCookieHeaderValue.Parse(reply.Headers.GetValues("Set-Cookie").Single());
        Require(cookie.Name == CookieName && cookie.HttpOnly && cookie.Secure && cookie.SameSite == SameSiteMode.Strict
            && cookie.Path == "/api/auth" && !cookie.Domain.HasValue && cookie.Expires.HasValue, "Unexpected cookie scope or attributes.");
        return cookie;
    }

    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class Session(AccessSession access, Guid id, string cookie, DateTimeOffset expires)
{
    internal AccessSession Access { get; } = access;
    internal Guid Id { get; } = id;
    internal string Cookie { get; } = cookie;
    internal DateTimeOffset Expires { get; } = expires;
}
