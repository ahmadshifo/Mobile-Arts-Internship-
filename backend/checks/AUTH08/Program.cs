using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence;
using MobiBoxLite.Infrastructure.Persistence.Development;
using static SessionHttp;

var root = Path.GetFullPath(".");
var clock = new ExpiringAccessClock();
var checkoutClock = new CheckoutClock();
Environment.SetEnvironmentVariable("Billing__DevelopmentDeclinedAttempts", "0");
await StaffAuthCheckHost.RunAsync(8, async (services, client, adminPassword) =>
{
    const string editorEmail = "editor@example.test";
    const string restrictedEmail = "restricted@example.test";
    var password = "Aa1" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
    var fixture = Path.Combine(root, "frontend", "subscribers.seed.json");
    Require(DevelopmentEnrollmentSeed.Import(db, fixture) == 14, "Could not seed browser test enrollments.");
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var editor = new ApplicationUser
    {
        Id = Guid.NewGuid(), UserName = editorEmail, Email = editorEmail, FullName = "Browser Staff",
        MustChangePassword = false
    };
    Require((await users.CreateAsync(editor, password)).Succeeded
        && (await users.AddToRoleAsync(editor, StaffRoles.Editor)).Succeeded, "Could not create the browser test editor.");

    var http = new SessionHttp(client);
    var admin = await http.Login("bootstrap@example.test", adminPassword);
    using var created = await http.Send(HttpMethod.Post, "/api/users", bearer: admin.Access.AccessToken,
        body: new CreateUserRequest(restrictedEmail, "New Browser Staff", password, StaffRoles.Editor));
    Require(created.StatusCode == System.Net.HttpStatusCode.Created, "Could not create the test staff account through the Admin API.");
    var firstLoginStaff = (await created.Content.ReadFromJsonAsync<StaffUser>())!;

    var routes = new RouteHttp(client);
    async Task<int> CreateService(string name, string keyword)
    {
        var result = await routes.Expect(HttpMethod.Post, "/api/services", 201, admin.Access.AccessToken,
            new CreateServiceRequest
            {
                Name = name, Provider = "Synthetic provider", Category = "Games",
                OperatorId = 1, Price = 1.25m, TrialDays = 0, Cycle = "Weekly",
                Keyword = keyword, Shortcode = "9821", SendWelcomeSms = false,
                NotificationUrl = "https://example.test/notify", Status = "Active"
            });
        return result.Json.GetProperty("id").GetInt32();
    }
    var serviceId = await CreateService("Permissions Check Service", "AUTHCHECK");
    var deleteServiceId = await CreateService("Permissions Delete Service", "AUTHDELETE");
    var checkout = new CheckoutChecks(routes, db, scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>(), checkoutClock);
    var paid = await checkout.Enroll(serviceId, "71000021");
    var starterId = await db.Subscriptions.AsNoTracking()
        .Where(s => s.StarterEnrollmentId != null && s.Status == SubscriptionStatus.Active)
        .OrderBy(s => s.Id).Select(s => s.Id).FirstAsync();
    clock.ShortenAccessForBrowser = true;

    var start = new ProcessStartInfo("node")
    {
        WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true
    };
    start.ArgumentList.Add(Path.Combine(root, "backend", "checks", "AUTH08", "browser-check.mjs"));
    start.Environment.Remove("ConnectionStrings__MobiBox");
    start.Environment.Remove("Jwt__SigningKey");
    start.Environment.Remove("Auth__BootstrapAdmin__Password");
    start.Environment.Remove("DEBUG");
    using var browser = Process.Start(start) ?? throw new InvalidOperationException("Could not launch the browser check.");
    await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
    {
        api = client.BaseAddress!.GetLeftPart(UriPartial.Authority), editorEmail, restrictedEmail, password,
        editorId = editor.Id, adminToken = admin.Access.AccessToken, adminPassword,
        serviceId, deleteServiceId, paidId = paid.SubscriptionId, starterId, firstLoginStaffId = firstLoginStaff.Id
    }));
    browser.StandardInput.Close();
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
    try
    {
        await browser.WaitForExitAsync(timeout.Token);
    }
    catch (OperationCanceledException)
    {
        if (!browser.HasExited) browser.Kill(entireProcessTree: true);
        await browser.WaitForExitAsync();
        throw new InvalidOperationException("Staff browser verification timed out.");
    }
    Require(browser.ExitCode == 0, "Staff browser verification failed.");

    var service = await db.Services.AsNoTracking().SingleAsync(s => s.Id == serviceId);
    Require(service.Name == "Permissions Check Service" && service.Provider == "Permissions browser edit"
        && service.Status == ServiceStatus.Paused && service.SubscriberCount == 0
        && service.CreatedBy == admin.Access.User.Id && service.UpdatedBy == firstLoginStaff.Id,
        "Service state or audit actors differed from the permitted browser writes.");
    var deleted = await db.Services.IgnoreQueryFilters().AsNoTracking().SingleAsync(s => s.Id == deleteServiceId);
    Require(deleted.DeletedAt != null && deleted.UpdatedBy == admin.Access.User.Id, "Admin delete actor was not saved.");
    var subscription = await db.Subscriptions.AsNoTracking().SingleAsync(s => s.Id == paid.SubscriptionId);
    Require(subscription.Status == SubscriptionStatus.Unsubscribed && subscription.CancelledBy == admin.Access.User.Id.ToString()
        && await db.Charges.CountAsync(c => c.SubscriptionId == paid.SubscriptionId && c.Kind == ChargeKind.Refund
            && c.Result == ChargeResult.Succeeded && c.OriginalChargeId == paid.PaymentId && c.AmountUsd == -1.25m) == 1,
        "The browser refund or cancellation actor did not persist.");
    Console.WriteLine("PASS MySQL confirmed permitted browser writes, audit actors and one linked refund.");

    var account = await db.Users.AsNoTracking().SingleAsync(u => u.Email == "directory-user@example.test");
    var role = await (from membership in db.UserRoles
                      join staffRole in db.Roles on membership.RoleId equals staffRole.Id
                      where membership.UserId == account.Id
                      select staffRole.Name).SingleAsync();
    Require(account.FullName == "Directory Review User" && account.IsEnabled && !account.MustChangePassword
        && account.LastLoginAtUtc.HasValue && role == StaffRoles.Viewer,
        "The directory account, role, status or first-login completion did not persist.");
    Console.WriteLine("PASS MySQL confirmed the browser-created staff account, assigned role and last login.");
}, services =>
{
    services.AddKeyedSingleton<TimeProvider>("StaffAuth", clock);
    services.AddSingleton<TimeProvider>(checkoutClock);
});

internal sealed class ExpiringAccessClock : TimeProvider
{
    // The real validator still enforces a 15-minute lifetime. Backdate issuance
    // so the browser can wait for the actual expiry without a 15-minute sleep.
    internal bool ShortenAccessForBrowser { get; set; }
    public override DateTimeOffset GetUtcNow() => ShortenAccessForBrowser
        ? DateTimeOffset.UtcNow.AddMinutes(-15).AddSeconds(12)
        : DateTimeOffset.UtcNow;
}
