using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Infrastructure.Persistence;
using static RouteHttp;
using static System.Net.Http.HttpMethod;

internal sealed class CheckoutClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    internal void Advance(TimeSpan amount) => now += amount;
}

internal sealed record PaidEnrollment(int SubscriptionId, int PaymentId, string Cookie);

internal sealed class CheckoutChecks(RouteHttp http, MobiBoxDbContext db, IDataProtectionProvider protection, CheckoutClock clock)
{
    internal async Task<PaidEnrollment> Enroll(int serviceId, string nationalNumber)
    {
        const string path = "/api/checkout";
        var offer = await http.Expect(Get, $"{path}/offers/{serviceId}", 200);
        var cookie = offer.Cookie ?? throw new InvalidOperationException("A fresh Checkout offer omitted its session cookie.");
        Require(cookie.StartsWith("MobiBox.Checkout=", StringComparison.Ordinal), "Offer did not issue a customer cookie.");
        var input = new StartCheckout(serviceId, "LB", nationalNumber, true,
            offer.Json.GetProperty("offerVersion").GetString(), offer.Json.GetProperty("termsVersion").GetString());
        await http.Expect(Post, path + "/start", 201, body: input, cookie: cookie, idempotent: true);
        await http.Expect(Get, path + "/session", 200, cookie: cookie);
        await http.Expect(Get, path + "/receipt", 404, cookie: cookie);
        await http.Expect(Post, path + "/resend", 429, body: new { }, cookie: cookie);
        clock.Advance(TimeSpan.FromSeconds(31));
        await http.Expect(Post, path + "/resend", 200, body: new { }, cookie: cookie);
        var phone = "+961" + nationalNumber;
        var challenge = await db.OtpChallenges.AsNoTracking().SingleAsync(c => c.PhoneE164 == phone);
        var inbox = protection.CreateProtector("checkout.dev-sms.v1", phone).ToTimeLimitedDataProtector();
        var code = Encoding.ASCII.GetString(inbox.Unprotect(challenge.SmsEnvelope!, out _));
        await http.Expect(Post, path + "/verify", 200, body: new { code }, cookie: cookie, idempotent: true);
        var receipt = await http.Expect(Get, path + "/receipt", 200, cookie: cookie);
        var enrollment = await db.Subscriptions.AsNoTracking().SingleAsync(s => s.Id == challenge.SubscriptionId);
        Require(enrollment.Status == SubscriptionStatus.Active
            && receipt.Json.GetProperty("subscriptionCode").GetString() == enrollment.SubscriptionCode, "Receipt did not match its enrollment.");
        var payment = await db.Charges.AsNoTracking().SingleAsync(c => c.SubscriptionId == enrollment.Id
            && c.Kind == ChargeKind.Payment && c.Result == ChargeResult.Succeeded);
        return new PaidEnrollment(enrollment.Id, payment.Id, cookie);
    }
}
