using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using MobiBoxLite.Application.Contracts;

internal sealed record Reply(JsonElement Json, Uri? Location, string? Cookie);
internal sealed record StaffLogin(AccessSession Access, string Cookie)
{
    internal string Token => Access.AccessToken;
    internal Guid Id => Access.User.Id;
}

internal sealed class RouteHttp(HttpClient client)
{
    internal async Task<Reply> Expect(HttpMethod method, string path, int status, string? token = null,
        object? body = null, string? cookie = null, bool idempotent = false, string? origin = "http://localhost:3000")
    {
        using var request = new HttpRequestMessage(method, path);
        if (origin != null) request.Headers.Add("Origin", origin);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (cookie != null) request.Headers.Add("Cookie", cookie);
        if (body != null) request.Content = JsonContent.Create(body);
        if (idempotent) request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var response = await client.SendAsync(request);
        var label = $"{method} {path}";
        Require((int)response.StatusCode == status, $"{label} expected {status}, received {(int)response.StatusCode}.");
        var type = response.Content.Headers.ContentType?.MediaType;
        var json = type?.EndsWith("json", StringComparison.OrdinalIgnoreCase) == true
            ? await response.Content.ReadFromJsonAsync<JsonElement>() : default;
        if (status is 401 or 403)
        {
            Require(type == "application/problem+json" && json.GetProperty("status").GetInt32() == status
                && !string.IsNullOrEmpty(json.GetProperty("title").GetString()), $"{label} missing ProblemDetails.");
        }
        if (status == 401 && path != "/api/auth/refresh" && path != "/api/auth/login")
            Require(response.Headers.WwwAuthenticate.Any(h => h.Scheme == "Bearer"), $"{label} missing bearer challenge.");
        var header = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? SetCookieHeaderValue.Parse(values.Single()) : null;
        return new Reply(json, response.Headers.Location, header == null ? null : $"{header.Name}={header.Value}");
    }

    internal async Task<StaffLogin> Login(string email, string password)
    {
        var result = await Expect(HttpMethod.Post, "/api/auth/login", 200, body: new { email, password });
        return new StaffLogin(result.Json.Deserialize<AccessSession>(JsonSerializerOptions.Web)!, result.Cookie!);
    }

    internal static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
