using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence;
using static RouteHttp;
using static System.Net.Http.HttpMethod;

var clock = new CheckoutClock();
await StaffAuthCheckHost.RunAsync(6, async (services, client, bootstrapPassword) =>
{
    using var scope = services.CreateScope();
    var sp = scope.ServiceProvider;
    var db = sp.GetRequiredService<MobiBoxDbContext>();
    var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
    var http = new RouteHttp(client);
    var admin = await http.Login("bootstrap@example.test", bootstrapPassword);
    var password = NewPassword();
    async Task<StaffLogin> Staff(string role, bool restricted)
    {
        var email = $"{role}-{restricted}@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, FullName = role,
            MustChangePassword = restricted };
        Require((await users.CreateAsync(user, password)).Succeeded && (await users.AddToRoleAsync(user, role)).Succeeded,
            "Could not create a synthetic staff account.");
        return await http.Login(email, password);
    }
    var editor = await Staff(StaffRoles.Editor, false);
    var viewer = await Staff(StaffRoles.Viewer, false);
    var restricted = new List<StaffLogin>();
    foreach (var role in new[] { StaffRoles.Admin, StaffRoles.Editor, StaffRoles.Viewer })
        restricted.Add(await Staff(role, true));
    var expired = sp.GetRequiredService<ITokenService>()
        .IssueAccessToken(admin.Access.User, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(-16)).AccessToken;

    const string catalog = "/api/services";
    var created = await http.Expect(Post, catalog, 201, editor.Token, Body("Original"));
    var id = created.Json.GetProperty("id").GetInt32();
    var service = $"{catalog}/{id}";
    Require(created.Location != null && new Uri(client.BaseAddress!, created.Location) == new Uri(client.BaseAddress!, service)
        && !created.Json.TryGetProperty("createdBy", out _) && !created.Json.TryGetProperty("updatedBy", out _),
        "Service create Location or response fields changed.");
    var rows = db.Services.IgnoreQueryFilters().AsNoTracking().Where(s => s.Id == id);
    var creation = await rows.Select(s => s.CreatedAt).SingleAsync();
    async Task Audit(Guid updater, string name, ServiceStatus status, int count, bool deleted = false)
    {
        var s = await rows.SingleAsync();
        Require(s.CreatedBy == editor.Id && s.UpdatedBy == updater && s.CreatedAt == creation
            && s.SubscriberCount == count && s.Name == name && s.Status == status && s.DeletedAt.HasValue == deleted,
            $"Incorrect persisted service or audit fields for {name}, {status}, count {count}, deleted {deleted}.");
    }
    await Audit(editor.Id, "Original", ServiceStatus.Active, 0);
    await http.Expect(Put, service, 200, admin.Token, Body("Updated"));
    await Audit(admin.Id, "Updated", ServiceStatus.Active, 0);
    await http.Expect(Put, service, 200, editor.Token, Body("Updated"));
    await Audit(admin.Id, "Updated", ServiceStatus.Active, 0);
    await http.Expect(Patch, service + "/status", 200, editor.Token, new { status = "Paused" });
    await Audit(editor.Id, "Updated", ServiceStatus.Paused, 0);
    await http.Expect(Patch, service + "/status", 200, admin.Token, new { status = "Paused" });
    await Audit(editor.Id, "Updated", ServiceStatus.Paused, 0);
    await http.Expect(Patch, service + "/status", 200, admin.Token, new { status = "Active" });
    await Audit(admin.Id, "Updated", ServiceStatus.Active, 0);
    await http.Expect(Put, service, 200, editor.Token, Body("Enrollment offer"));
    await Audit(editor.Id, "Enrollment offer", ServiceStatus.Active, 0);
    await http.Expect(Post, catalog, 409, admin.Token, Body("Conflicting service"));
    await http.Expect(Put, service, 409, admin.Token, Body("Conflicting edit", "PLAY", "1234"));
    await http.Expect(Patch, service + "/status", 400, admin.Token, new { status = "Other" });
    await Audit(editor.Id, "Enrollment offer", ServiceStatus.Active, 0);
    await http.Expect(Patch, catalog + "/4/status", 200, editor.Token, new { status = "Active" });
    var legacy = await db.Services.AsNoTracking().SingleAsync(s => s.Id == 4);
    Require(legacy.CreatedBy == null && legacy.UpdatedBy == editor.Id, "Legacy service lost its unknown creator.");
    Console.WriteLine("PASS MySQL actor IDs on create, edit and status, preserved creator and timestamp, no-op writes, validation and conflict.");

    var checkout = new CheckoutChecks(http, db, sp.GetRequiredService<IDataProtectionProvider>(), clock);
    await http.Expect(Get, $"/api/checkout/offers/{id}", 403, origin: "http://localhost:3015");
    var paid = await checkout.Enroll(id, "71000011");
    var plain = await checkout.Enroll(id, "71000012");
    await Audit(editor.Id, "Enrollment offer", ServiceStatus.Active, 2);
    await http.Expect(Get, service, 401, cookie: paid.Cookie);
    await http.Expect(Get, "/api/checkout/receipt", 404, admin.Token, cookie: admin.Cookie);
    await http.Expect(Delete, "/api/checkout/session", 204, cookie: plain.Cookie);
    await http.Expect(Get, "/api/checkout/receipt", 404, cookie: plain.Cookie);
    await http.Expect(Get, "/api/checkout/receipt", 200, cookie: paid.Cookie);
    Console.WriteLine("PASS all seven public Checkout routes, OTP and receipt, and isolation between staff and customer sessions.");

    var subscription = $"/api/subscriptions/{paid.SubscriptionId}";
    var unsubscribe = subscription + "/unsubscribe";
    var refund = new { reason = "Customer request", refundChargeId = paid.PaymentId };
    var cancel = new { reason = "Customer request", refundChargeId = (int?)null };
    var callers = new List<(string? Token, int Read, bool Edit, bool Admin)>
    {
        (null, 401, false, false), (expired, 401, false, false), (viewer.Token, 200, false, false),
        (editor.Token, 200, true, false), (admin.Token, 200, true, true)
    };
    callers.AddRange(restricted.Select(r => ((string?)r.Token, 403, false, false)));
    var snapshot = await Snapshot();
    foreach (var caller in callers)
    {
        var (token, read, edit, isAdmin) = caller;
        var denial = read == 401 ? 401 : 403;
        foreach (var path in new[] { catalog, service, "/api/operators", "/api/subscriptions", "/WeatherForecast" })
            await http.Expect(Get, path, read, token);
        var detail = await http.Expect(Get, subscription, read, token);
        if (read == 200)
            Require(detail.Json.GetProperty("canUnsubscribe").GetBoolean() == isAdmin
                && (detail.Json.GetProperty("refundableCharge").ValueKind == JsonValueKind.Object) == isAdmin,
                "Subscriber detail exposed the wrong available actions.");
        foreach (var path in new[] { "/openapi/v1.json", "/scalar/v1" })
            await http.Expect(Get, path, isAdmin ? 200 : denial, token);
        if (!edit)
        {
            await http.Expect(Post, catalog, denial, token, Body("Denied create", "DENIED"));
            await http.Expect(Put, service, denial, token, Body("Denied edit"));
            await http.Expect(Patch, service + "/status", denial, token, new { status = "Paused" });
        }
        if (!isAdmin)
        {
            await http.Expect(Delete, service, denial, token);
            await http.Expect(Post, unsubscribe, denial, token, cancel, idempotent: true);
            await http.Expect(Post, unsubscribe, denial, token, refund, idempotent: true);
        }
        Require(await Snapshot() == snapshot, "Denied request changed a catalog, enrollment, audit or ledger record.");
    }
    await http.Expect(Get, "/api/subscriptions/2147483647", 404, viewer.Token);
    await http.Expect(Post, "/api/auth/register", 401);
    await http.Expect(Post, "/api/auth/register", 404, admin.Token);
    Console.WriteLine("PASS route matrix for Admin, Editor, Viewer, all three restricted roles, signed-out and expired JWTs. Denials returned 401/403 ProblemDetails and preserved MySQL rows.");

    foreach (var token in new string?[] { null, expired })
    {
        await http.Expect(Get, "/api/auth/me", 401, token);
        await http.Expect(Post, "/api/auth/change-password", 401, token, new { });
        await http.Expect(Post, "/api/auth/logout", 401, token);
    }
    await http.Expect(Post, "/api/auth/refresh", 401);
    foreach (var account in restricted)
    {
        var me = await http.Expect(Get, "/api/auth/me", 200, account.Token);
        Require(me.Json.GetProperty("mustChangePassword").GetBoolean(), "Self profile lost its restriction.");
        var refresh = await http.Expect(Post, "/api/auth/refresh", 200, cookie: account.Cookie);
        var refreshed = refresh.Json.Deserialize<AccessSession>(JsonSerializerOptions.Web)!;
        Require(refreshed.User.MustChangePassword, "Refresh lost its restriction.");
        await http.Expect(Get, catalog, 403, refreshed.AccessToken);
        var newPassword = NewPassword();
        await http.Expect(Post, "/api/auth/change-password", 204, account.Token, new { currentPassword = password, newPassword });
        await http.Expect(Get, catalog, 403, account.Token);
        await http.Expect(Post, "/api/auth/logout", 204, account.Token);
        var full = await http.Login(account.Access.User.Email, newPassword);
        await http.Expect(Get, catalog, 200, full.Token);
    }
    Console.WriteLine("PASS restricted self-service, restricted refresh and fresh login after password change.");

    var refunded = await http.Expect(Post, unsubscribe, 200, admin.Token, refund, idempotent: true);
    var cancelled = await http.Expect(Post, $"/api/subscriptions/{plain.SubscriptionId}/unsubscribe", 200, admin.Token, cancel, idempotent: true);
    Require(refunded.Json.GetProperty("totalPaid").GetDecimal() == 0 && cancelled.Json.GetProperty("totalPaid").GetDecimal() == 1.25m
        && await db.Subscriptions.CountAsync(s => s.Status == SubscriptionStatus.Unsubscribed && s.CancelledBy == admin.Id.ToString()) == 2
        && await db.Charges.CountAsync(c => c.Kind == ChargeKind.Refund && c.OriginalChargeId == paid.PaymentId && c.AmountUsd == -1.25m) == 1,
        "Admin cancellation, actor or refund ledger did not persist.");
    await Audit(editor.Id, "Enrollment offer", ServiceStatus.Active, 0);
    await http.Expect(Delete, service, 204, admin.Token);
    await Audit(admin.Id, "Enrollment offer", ServiceStatus.Active, 0, deleted: true);
    await http.Expect(Get, service, 404, editor.Token);
    await http.Expect(Delete, service, 404, admin.Token);
    var history = await http.Expect(Get, subscription, 200, viewer.Token);
    Require(history.Json.GetProperty("service").GetProperty("isDeleted").GetBoolean(), "Archived enrollment disappeared.");
    Console.WriteLine("PASS Admin unsubscribe with and without refund, ledger and catalog counts, soft-delete audit and subscriber history.");

    await ServicesHttpChecks.RunAsync(client, admin.Token);
    Console.WriteLine("AUTH-06 checks passed.");

    // Extra actor fields supplied by clients must have no effect on the saved service.
    object Body(string name, string keyword = "AUTHCHECK", string shortcode = "9812") => new
    {
        name, provider = "Synthetic provider", category = "Games", description = "Permission check",
        operatorId = 1, price = 1.25m, cycle = "Weekly", trialDays = 0, keyword, shortcode,
        notificationUrl = "https://example.test/notify", sendWelcomeSms = false, status = "Active",
        createdBy = viewer.Id, updatedBy = viewer.Id
    };
    async Task<string> Snapshot() => JsonSerializer.Serialize(new
    {
        catalog = await db.Services.IgnoreQueryFilters().AsNoTracking().OrderBy(s => s.Id).ToListAsync(),
        subscriptions = await db.Subscriptions.AsNoTracking().OrderBy(s => s.Id).ToListAsync(),
        charges = await db.Charges.AsNoTracking().OrderBy(c => c.Id).ToListAsync()
    });
}, collection => collection.AddSingleton<TimeProvider>(clock));

static string NewPassword() => "Aa1" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
