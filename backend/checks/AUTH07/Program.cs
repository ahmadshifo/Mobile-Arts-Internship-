using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Infrastructure.Persistence;
using static SessionHttp;
using static System.Net.Http.HttpMethod;

await StaffAuthCheckHost.RunAsync(7, async (services, client, bootstrapPassword) =>
{
    var api = new SessionHttp(client);
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
    var admin = await api.Login("bootstrap@example.test", bootstrapPassword);
    var adminId = admin.Access.User.Id;
    var initialPassword = NewPassword();
    const string usersPath = "/api/users";
    const string editorEmail = "auth07-editor@example.test";
    const string viewerEmail = "auth07-viewer@example.test";
    const string adminEmail = "auth07-admin@example.test";
    var unknownId = Guid.NewGuid();

    async Task<JsonElement> Expect(HttpMethod method, string path, int status, string? token = null,
        object? body = null, string? field = null) =>
        await CheckResponse(await api.Send(method, path, bearer: token, body: body), status, $"{method} {path}", field);

    Task<JsonElement> AsAdmin(HttpMethod method, string path, int status, object? body = null, string? field = null) =>
        Expect(method, path, status, admin.Access.AccessToken, body, field);

    Task<JsonElement> SetRole(Guid id, string role, int status = 200) =>
        AsAdmin(Put, $"{usersPath}/{id}/role", status, new UpdateUserRoleRequest(role));

    Task<JsonElement> SetEnabled(Guid id, bool enabled) =>
        AsAdmin(Patch, $"{usersPath}/{id}/status", 200, new UpdateUserStatusRequest(enabled));

    async Task<string?> StoredRole(Guid id) => await (
        from membership in db.UserRoles.AsNoTracking()
        join role in db.Roles on membership.RoleId equals role.Id
        where membership.UserId == id
        select role.Name).SingleOrDefaultAsync();

    async Task ForbiddenMatrix(string? token, int status)
    {
        await Expect(Get, usersPath, status, token);
        await Expect(Post, usersPath, status, token, MakeRequest("denied@example.test", StaffRoles.Admin));
        await Expect(Put, $"{usersPath}/{adminId}/role", status, token, new UpdateUserRoleRequest(StaffRoles.Viewer));
        await Expect(Patch, $"{usersPath}/{adminId}/status", status, token, new UpdateUserStatusRequest(false));
    }

    CreateUserRequest MakeRequest(string email, string role) => new(email, "  Synthetic Staff  ", initialPassword, role);

    async Task<StaffUser> Create(string email, string role)
    {
        var created = CheckUser(await AsAdmin(Post, usersPath, 201, MakeRequest(" " + email + " ", role)));
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == created.Id);
        Require(created.Email == email && created.FullName == "Synthetic Staff" && created.Role == role
            && created.IsEnabled && created.MustChangePassword && created.LastLoginAt == null
            && stored.MustChangePassword && stored.IsEnabled && stored.LastLoginAtUtc == null
            && stored.LockoutEnabled && stored.UserName == created.Id.ToString("N")
            && stored.NormalizedEmail == email.ToUpperInvariant()
            && !string.IsNullOrWhiteSpace(stored.PasswordHash) && stored.PasswordHash != initialPassword
            && await StoredRole(created.Id) == role, "Account creation or its safe response differed from the contract.");
        return created;
    }

    async Task<Session> FinishFirstLogin(StaffUser staff, string newPassword)
    {
        var restricted = await api.Login(staff.Email, initialPassword);
        Require(restricted.Access.User.MustChangePassword && restricted.Access.User.Role == staff.Role,
            "New staff login lost its assigned role or first-login flag.");
        await ForbiddenMatrix(restricted.Access.AccessToken, 403);
        await Expect(Post, "/api/auth/change-password", 204, restricted.Access.AccessToken,
            new ChangePasswordRequest(initialPassword, newPassword));
        await api.Rejected(restricted.Cookie);
        await ForbiddenMatrix(restricted.Access.AccessToken, 403);
        var signedIn = await api.Login(staff.Email, newPassword);
        Require(!signedIn.Access.User.MustChangePassword, "Fresh login is still restricted.");
        return signedIn;
    }

    await ForbiddenMatrix(null, 401);
    var valid = MakeRequest(editorEmail, StaffRoles.Editor);
    foreach (var (request, field) in new[]
    {
        (valid with { Email = "invalid" }, "email"),
        (valid with { FullName = "  " }, "fullName"),
        (valid with { FullName = new string('X', 161) }, "fullName"),
        (valid with { InitialPassword = null }, "initialPassword"),
        (valid with { InitialPassword = "Aa12345" }, "initialPassword"),
        (valid with { InitialPassword = "aaaa1234" }, "initialPassword"),
        (valid with { InitialPassword = "AAAA1234" }, "initialPassword"),
        (valid with { InitialPassword = "Aaaaaaaa" }, "initialPassword"),
        (valid with { Role = "Owner" }, "role")
    })
        await AsAdmin(Post, usersPath, 400, request, field);
    await AsAdmin(Put, $"{usersPath}/{adminId}/role", 400, new UpdateUserRoleRequest("Owner"), "role");
    await AsAdmin(Patch, $"{usersPath}/{adminId}/status", 400, new { }, "isEnabled");
    await AsAdmin(Patch, $"{usersPath}/{adminId}/status", 400, new { isEnabled = "false" });
    await SetRole(unknownId, StaffRoles.Viewer, 404);
    await AsAdmin(Patch, $"{usersPath}/{unknownId}/status", 404, new UpdateUserStatusRequest(false));
    Require(await db.Users.CountAsync() == 1, "Validation or denial persisted a staff account.");

    var editor = await Create(editorEmail, StaffRoles.Editor);
    var viewer = await Create(viewerEmail, StaffRoles.Viewer);
    var secondAdmin = await Create(adminEmail, StaffRoles.Admin);
    await AsAdmin(Post, usersPath, 409, MakeRequest("  " + editorEmail.ToUpperInvariant() + "  ", StaffRoles.Admin));
    var competingCreates = await Task.WhenAll(new[] { "race@example.test", "RACE@EXAMPLE.TEST" }
        .Select(email => api.Send(Post, usersPath, bearer: admin.Access.AccessToken, body: MakeRequest(email, StaffRoles.Viewer))));
    try
    {
        Require(competingCreates.Count(r => r.StatusCode == HttpStatusCode.Created) == 1
            && competingCreates.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1, "Duplicate creates did not return 201 and 409.");
        CheckUser(await CheckResponse(competingCreates.Single(r => r.IsSuccessStatusCode), 201, "Concurrent create"));
        await CheckResponse(competingCreates.Single(r => !r.IsSuccessStatusCode), 409, "Concurrent duplicate");
    }
    finally { foreach (var response in competingCreates) response.Dispose(); }

    var list = (await AsAdmin(Get, usersPath, 200)).EnumerateArray().Select(CheckUser).ToArray();
    Require(list.Length == 5 && list.Select(u => u.Id).Distinct().Count() == list.Length
        && list.Single(u => u.Id == editor.Id) == editor
        && list.Single(u => u.Id == adminId).LastLoginAt is { Kind: DateTimeKind.Utc },
        "List was missing a safe profile, new account state or UTC last login.");
    Require(await db.UserRoles.CountAsync() == list.Length, "A provisioned user did not have exactly one role.");
    Console.WriteLine("PASS safe Users list and create, validation ProblemDetails, unknown IDs and normalized duplicate email including concurrent creates.");

    var editorPassword = NewPassword();
    var editorSession = await FinishFirstLogin(editor, editorPassword);
    var viewerSession = await FinishFirstLogin(viewer, NewPassword());
    var secondAdminSession = await FinishFirstLogin(secondAdmin, NewPassword());
    await ForbiddenMatrix(editorSession.Access.AccessToken, 403);
    await ForbiddenMatrix(viewerSession.Access.AccessToken, 403);
    await Expect(Get, usersPath, 200, secondAdminSession.Access.AccessToken);
    var adminState = db.Users.AsNoTracking().Where(u => u.Id == adminId);
    var adminTokens = db.StaffRefreshTokens.AsNoTracking().Where(t => t.UserId == adminId);
    var originalStamp = await adminState.Select(u => u.ConcurrencyStamp).SingleAsync();
    var originalSessions = await adminTokens.CountAsync();
    await AsAdmin(Put, $"{usersPath}/{adminId}/role", 403, new { role = StaffRoles.Editor, actorId = editor.Id });
    await SetRole(adminId, StaffRoles.Viewer, 403);
    await AsAdmin(Patch, $"{usersPath}/{adminId}/status", 403, new { isEnabled = false, actorId = editor.Id });
    Require(await StoredRole(adminId) == StaffRoles.Admin
        && await adminState.AnyAsync(u => u.IsEnabled && u.ConcurrencyStamp == originalStamp)
        && await adminTokens.CountAsync() == originalSessions
        && !await adminTokens.AnyAsync(t => t.RevokedAtUtc != null || t.ConsumedAtUtc != null),
        "A prohibited self-change altered the Admin account or its refresh sessions.");
    await api.Rotate(admin);
    Console.WriteLine("PASS restricted and role-based denials on all Users routes, fresh sign-in for new staff, both self-Admin rules and retained session.");

    var target = editor.Id;
    var updates = await Task.WhenAll(SetRole(target, StaffRoles.Viewer), SetRole(target, StaffRoles.Admin));
    Require(CheckUser(updates[0]).Role == StaffRoles.Viewer && CheckUser(updates[1]).Role == StaffRoles.Admin
        && await StoredRole(target) is StaffRoles.Viewer or StaffRoles.Admin,
        "Parallel role replacements did not commit exactly one assignment per user.");
    Require(CheckUser(await SetRole(target, StaffRoles.Viewer)).Role == StaffRoles.Viewer
        && CheckUser(await SetRole(target, StaffRoles.Viewer)).Role == StaffRoles.Viewer
        && await StoredRole(target) == StaffRoles.Viewer, "Role replacement or its repeat was inconsistent.");
    await api.Me(editorSession, StaffRoles.Editor);
    var newRole = await api.Rotate(editorSession);
    Require(newRole.Access.User.Role == StaffRoles.Viewer, "Refresh did not pick up the role change.");
    var otherDevice = await api.Login(editorEmail, editorPassword);
    var roleBeforeDisable = await StoredRole(target);
    var loginBeforeDisable = await db.Users.Where(u => u.Id == target).Select(u => u.LastLoginAtUtc).SingleAsync();
    var rotation = api.Refresh(newRole.Cookie);
    var disable = SetEnabled(target, false);
    await Task.WhenAll(rotation, disable);
    using (var reply = await rotation)
    {
        if (reply.IsSuccessStatusCode)
            await api.Rejected((await SessionHttp.ReadSession(reply)).Cookie);
        else
            Require(reply.StatusCode == HttpStatusCode.Unauthorized && !reply.Headers.Contains("Set-Cookie"),
                "Failed refresh racing disable changed the browser cookie.");
    }
    var disabled = CheckUser(await disable);
    Require(!disabled.IsEnabled && disabled.Role == roleBeforeDisable
        && disabled.LastLoginAt == loginBeforeDisable
        && await db.Users.AnyAsync(u => u.Id == target && !u.IsEnabled)
        && !await db.StaffRefreshTokens.AnyAsync(t => t.UserId == target && t.ConsumedAtUtc == null && t.RevokedAtUtc == null),
        "Disable did not persist account status and revoke its outstanding tokens.");
    var failure = await Expect(Post, "/api/auth/login", 401, body: new { email = editorEmail, password = editorPassword });
    Require(failure.GetProperty("detail").GetString() == "Invalid email or password.", "Disable disclosed login state.");
    await api.Me(newRole, StaffRoles.Viewer);
    var enabled = CheckUser(await SetEnabled(target, true));
    Require(enabled.IsEnabled && enabled.Role == roleBeforeDisable, "Re-enable changed the role or did not persist.");
    await api.Rejected(newRole.Cookie);
    await api.Rejected(otherDevice.Cookie);
    Require((await api.Login(editorEmail, editorPassword)).Access.User.Role == StaffRoles.Viewer, "Re-enabled staff could not sign in.");
    await api.Rotate(viewerSession);
    Console.WriteLine("PASS parallel and repeatable role changes, next-refresh role, access JWT snapshot, disable versus refresh, and revocation after re-enable.");

    // The disposable schema has no Editor memberships now. With its Editor role absent,
    // Identity fails after removing the old membership or inserting the new account.
    Require(await db.Roles.Where(role => role.Name == StaffRoles.Editor).ExecuteDeleteAsync() == 1,
        "Could not arrange the missing role test.");
    await SetRole(target, StaffRoles.Editor, 500);
    var failedCreateEmail = "rollback@example.test";
    await AsAdmin(Post, usersPath, 500, MakeRequest(failedCreateEmail, StaffRoles.Editor));
    Require(await StoredRole(target) == StaffRoles.Viewer && !await db.Users.AnyAsync(u => u.Email == failedCreateEmail),
        "Failed role assignment left a partial account or replacement.");
    Console.WriteLine("PASS an Identity role-assignment failure rolls back both account creation and role replacement.");
    Console.WriteLine("AUTH-07 checks passed.");
});

static async Task<JsonElement> CheckResponse(HttpResponseMessage response, int status, string label, string? field = null)
{
    using (response)
    {
        Require((int)response.StatusCode == status, $"{label} expected {status}, received {(int)response.StatusCode}.");
        if (status is 204 or 500) return default;
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (status >= 400)
        {
            Require(response.Content.Headers.ContentType?.MediaType == "application/problem+json"
                && json.GetProperty("status").GetInt32() == status, $"{label} missing ProblemDetails.");
        }
        if (field != null)
            Require(json.GetProperty("errors").TryGetProperty(field, out _), $"{label} missing validation for {field}.");
        return json;
    }
}

static StaffUser CheckUser(JsonElement json)
{
    var fields = json.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);
    Require(fields.SequenceEqual(["email", "fullName", "id", "isEnabled", "lastLoginAt", "mustChangePassword", "role"]),
        "Users returned fields outside the safe staff contract.");
    return json.Deserialize<StaffUser>(JsonSerializerOptions.Web)!;
}

static string NewPassword() => "Aa1" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
