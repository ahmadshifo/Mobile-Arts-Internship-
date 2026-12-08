using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Services;

public sealed class CheckoutManager(ICheckoutRepository store, ICheckoutSms sms, TimeProvider clock,
    BillingManager billing) : ICheckoutManager
{
    private const int MaxAttempts = 3;
    private const int MaxSends = 3;
    private const string Terms = "2026-12";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    public Task<CheckoutOffer> OfferAsync(int id, CancellationToken ct) => OfferAsync(id, false, ct);

    public Task<CheckoutSession> SessionAsync(byte[] session, CancellationToken ct)
    {
        var digest = SHA256.HashData(session);
        return store.InSessionAsync<CheckoutSession>(digest, async () =>
        {
            var challenge = await FindAsync(digest, ct);
            if (challenge.ConsumedAt.HasValue)
                return new VerifiedCheckout();

            var enrollment = await store.EnrollmentAsync(challenge.SubscriptionId!.Value, ct);
            return Pending(challenge, enrollment.ServiceNameAtEnrollment);
        }, ct);
    }

    public Task ResetAsync(byte[] session, CancellationToken ct)
    {
        var digest = SHA256.HashData(session);
        return store.InSessionAsync(digest, async () =>
        {
            var challenge = await store.ChallengeAsync(digest, ct);
            if (challenge is null)
                return false;

            challenge.SessionDigest = RandomNumberGenerator.GetBytes(32);
            challenge.CodeVerifier = null;
            challenge.SmsEnvelope = null;
            challenge.InvalidatedAt ??= clock.GetUtcNow().UtcDateTime;

            if (challenge.ConsumedAt is null)
            {
                var enrollment = await store.EnrollmentAsync(challenge.SubscriptionId!.Value, ct);
                if (enrollment.Status == SubscriptionStatus.PendingOtp)
                    enrollment.Status = SubscriptionStatus.Failed;
            }

            return true;
        }, ct);
    }

    private async Task<CheckoutOffer> OfferAsync(int id, bool lockService, CancellationToken ct)
    {
        var service = await store.AvailableServiceAsync(id, lockService, ct)
            ?? throw new CheckoutException(404, "offer_unavailable", "This service is unavailable.");
        var carriers = new List<CheckoutCarrier>();
        foreach (var op in await store.CarriersAsync(ct))
        {
            var carrier = op.Name switch
            {
                "Cedar Mobile" => new CheckoutCarrier(op.Id, op.Name, "LB", "Lebanon", "+961"),
                "Gulf Connect" => new CheckoutCarrier(op.Id, op.Name, "KW", "Kuwait", "+965"),
                "Nova Telecom" => new CheckoutCarrier(op.Id, op.Name, "AE", "UAE", "+971"),
                _ => null
            };
            if (carrier != null) carriers.Add(carrier);
        }

        var offer = new CheckoutOffer(id, service.Name, service.Description,
            new OperatorDto(service.OperatorId, service.Operator!.Name), carriers, service.Price, "USD",
            service.Cycle, service.TrialDays, "", Terms, new CancellationCommand("STOP " + service.Keyword, service.Shortcode));
        var version = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(offer)));
        return offer with { OfferVersion = version };
    }

    public Task<PendingCheckout> StartAsync(byte[] session, Guid key, StartCheckout input, CancellationToken ct)
    {
        if (!input.AcceptedTerms)
            throw new CheckoutException(400, "consent_required", "Accept the offer terms to continue.");
        var digest = SHA256.HashData(session);
        return store.InSessionAsync(digest, async () =>
        {
            var offer = await OfferAsync(input.ServiceId, true, ct);
            if (input.TermsVersion != offer.TermsVersion || input.OfferVersion != offer.OfferVersion)
                throw ChangedOffer();
            var carrier = offer.BillingOptions.SingleOrDefault(o => o.CountryCode == input.CountryCode)
                ?? throw new CheckoutException(400, "invalid_country", "Choose an available billing country.");
            var phone = Normalize(carrier, input.NationalNumber);
            var existing = await store.ChallengeAsync(digest, ct);
            if (existing != null)
            {
                if (existing.StartRequestId == key && existing.PhoneE164 == phone && existing.ServiceId == input.ServiceId
                    && existing.OfferVersion == offer.OfferVersion && existing.ConsumedAt == null && existing.InvalidatedAt == null)
                    return Pending(existing, offer.ServiceName);
                throw new CheckoutException(409, "request_conflict", "This session already has a checkout.");
            }

            var person = await store.GetOrCreateSubscriberAsync(phone, Mask(phone), ct);
            var now = clock.GetUtcNow().UtcDateTime;
            if (await store.RecentlySentAsync(phone, now, ct))
                throw new CheckoutException(429, "send_cooldown", "Wait before requesting another code.", retryAfter: 30);
            var pending = new Subscription
            {
                SubscriberId = person.Id, ServiceId = offer.ServiceId, BillingOperatorId = carrier.OperatorId,
                Status = SubscriptionStatus.PendingOtp, ServiceNameAtEnrollment = offer.ServiceName,
                BillingCountry = carrier.CountryName, Channel = "Web checkout (OTP)", SubscribedAt = now,
                PriceUsd = offer.Price, BillingCycle = offer.Cycle, TrialDays = offer.TrialDays,
                OfferVersion = offer.OfferVersion, TermsVersion = offer.TermsVersion, ConsentedAt = now
            };
            var challenge = new OtpChallenge
            {
                SessionDigest = digest, StartRequestId = key, PhoneE164 = phone, ServiceId = offer.ServiceId,
                BillingOperatorId = carrier.OperatorId, PriceUsd = offer.Price, BillingCycle = offer.Cycle,
                TrialDays = offer.TrialDays, OfferVersion = offer.OfferVersion, TermsVersion = offer.TermsVersion,
                ConsentedAt = now, CreatedAt = now, ExpiresAt = now + Lifetime, ResendAfter = now + Cooldown,
                CancellationKeyword = carrier.OperatorId == offer.CatalogOperator.Id ? offer.Cancellation.Keyword : null,
                CancellationShortcode = carrier.OperatorId == offer.CatalogOperator.Id ? offer.Cancellation.Shortcode : null
            };
            var code = ReplaceCode(session, challenge, now);
            challenge.SmsEnvelope = sms.PrepareMessage(phone, code);
            await store.AddPendingAsync(pending, challenge, ct);
            return Pending(challenge, pending.ServiceNameAtEnrollment);
        }, ct);
    }

    public Task<PendingCheckout> ResendAsync(byte[] session, CancellationToken ct)
    {
        var digest = SHA256.HashData(session);
        return store.InSessionAsync(digest, async () =>
        {
            var c = await FindAsync(digest, ct);
            RequirePending(c);
            var now = clock.GetUtcNow().UtcDateTime;
            if (c.SendCount >= MaxSends)
                throw new CheckoutException(409, "send_limit", "This checkout has reached its send limit.");
            if (now < c.ResendAfter)
                throw new CheckoutException(429, "send_cooldown", "Wait before resending.",
                    retryAfter: (int)Math.Ceiling((c.ResendAfter - now).TotalSeconds));
            await RequireCurrentOffer(c, ct);
            var code = ReplaceCode(session, c, now);
            c.SmsEnvelope = sms.PrepareMessage(c.PhoneE164, code);
            var enrollment = await store.EnrollmentAsync(c.SubscriptionId!.Value, ct);
            return Pending(c, enrollment.ServiceNameAtEnrollment);
        }, ct);
    }

    public async Task<VerifiedCheckout> VerifyAsync(byte[] session, Guid key, VerifyCheckout input, CancellationToken ct)
    {
        if (input.Code is not { Length: 4 } code || !code.All(char.IsAsciiDigit))
            throw new CheckoutException(400, "invalid_code_format", "Enter four digits.");
        var digest = SHA256.HashData(session);
        var error = await store.InSessionAsync<CheckoutException?>(digest, async () =>
        {
            var c = await FindAsync(digest, ct);
            var matches = MatchesCurrent(session, c, code);
            if (c.ConsumedAt.HasValue && c.LastVerifyRequestId == key && matches)
                return null;
            RequirePending(c);
            if (matches) await RequireCurrentOffer(c, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            if (now >= c.ExpiresAt)
                throw new CheckoutException(410, "code_expired", "The code has expired.");
            if (c.LastVerifyRequestId == key)
                throw new CheckoutException(422, "incorrect_code", "This verification attempt already failed.", MaxAttempts - c.AttemptCount);

            c.LastVerifyRequestId = key;
            if (!matches)
            {
                c.AttemptCount++;
                if (c.AttemptCount == MaxAttempts)
                {
                    c.InvalidatedAt = now;
                    c.SmsEnvelope = null;
                    (await store.EnrollmentAsync(c.SubscriptionId!.Value, ct)).Status = SubscriptionStatus.Failed;
                }
                // Return the failure so the transaction commits the attempt before the HTTP error is raised.
                return new CheckoutException(422, "incorrect_code", "The code is incorrect.", MaxAttempts - c.AttemptCount);
            }
            var enrollment = await store.EnrollmentAsync(c.SubscriptionId!.Value, ct);
            enrollment.Activate(now);
            await store.IncrementSubscriberCountAsync(enrollment.ServiceId, ct);
            billing.TryBill(enrollment, now);
            enrollment.Subscriber!.PhoneVerifiedAt ??= now;
            c.ConsumedAt = now;
            c.SmsEnvelope = null;
            return null;
        }, ct);
        if (error != null) throw error;
        return new VerifiedCheckout();
    }

    public Task<CheckoutReceipt> ReceiptAsync(byte[] session, CancellationToken ct)
    {
        var digest = SHA256.HashData(session);
        return store.InSessionAsync(digest, async () =>
        {
            var c = await FindAsync(digest, ct);
            if (c.ConsumedAt == null) throw Missing();
            var enrollment = await store.EnrollmentAsync(c.SubscriptionId!.Value, ct);
            var command = c.CancellationKeyword != null && c.CancellationShortcode != null
                ? new CancellationCommand(c.CancellationKeyword, c.CancellationShortcode) : null;
            return new CheckoutReceipt(enrollment.SubscriptionCode!, enrollment.ServiceNameAtEnrollment, Mask(c.PhoneE164),
                enrollment.TrialEndsAt is DateTime trialEnds ? AsUtc(trialEnds) : null,
                c.TrialDays, c.PriceUsd, "USD", c.BillingCycle, "NotSent", command);
        }, ct);
    }

    private async Task<OtpChallenge> FindAsync(byte[] digest, CancellationToken ct) =>
        await store.ChallengeAsync(digest, ct) ?? throw Missing();

    private async Task RequireCurrentOffer(OtpChallenge c, CancellationToken ct)
    {
        if ((await OfferAsync(c.ServiceId, true, ct)).OfferVersion != c.OfferVersion) throw ChangedOffer();
    }

    private static CheckoutException ChangedOffer() => new(409, "offer_changed", "Review the current offer and terms.");
    public static CheckoutException Missing() => new(404, "checkout_not_found", "Checkout not found.");

    private static void RequirePending(OtpChallenge c)
    {
        if (c.ConsumedAt.HasValue) throw new CheckoutException(409, "code_used", "This code has already been used.");
        if (c.InvalidatedAt.HasValue || c.AttemptCount >= MaxAttempts)
            throw new CheckoutException(409, "checkout_locked", "This checkout is locked.", 0);
    }

    private static string Normalize(CheckoutCarrier carrier, string? input)
    {
        if (input is null || input.Length > 32 || !Regex.IsMatch(input, @"\A[0-9 ()-]+\z"))
            throw new CheckoutException(400, "invalid_phone", "Enter a national mobile number.");
        var digits = string.Concat(input.Where(char.IsAsciiDigit));
        if (carrier.CountryCode is "LB" or "AE" && digits.StartsWith('0')) digits = digits[1..];
        var valid = carrier.CountryCode switch
        {
            "LB" => digits.Length is 7 or 8,
            "KW" => digits.Length == 8,
            "AE" => digits.Length == 9,
            _ => false
        };
        if (!valid || digits.StartsWith('0'))
            throw new CheckoutException(400, "invalid_phone", "Check the mobile number for the selected country.");
        return carrier.DialCode + digits;
    }

    private static string Mask(string phone) => $"{phone[..4]} {phone.Substring(4, 2)} ••• {phone[^3..]}";

    private PendingCheckout Pending(OtpChallenge c, string serviceName)
    {
        var locked = c.InvalidatedAt.HasValue || c.AttemptCount >= MaxAttempts;
        return new PendingCheckout(locked ? "Locked" : "PendingOtp", Mask(c.PhoneE164), 4, MaxAttempts - c.AttemptCount,
            AsUtc(c.ExpiresAt), AsUtc(c.ResendAfter), clock.GetUtcNow().UtcDateTime, !locked && c.SendCount < MaxSends,
            serviceName, c.PriceUsd, "USD", c.BillingCycle, c.TrialDays);
    }

    private static DateTime AsUtc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);

    private static byte[] Verifier(byte[] session, string code) =>
        HMACSHA256.HashData(session, Encoding.ASCII.GetBytes(code));

    private static bool MatchesCurrent(byte[] session, OtpChallenge c, string code) =>
        c.CodeVerifier is { Length: >= 32 } history &&
        CryptographicOperations.FixedTimeEquals(history.AsSpan(history.Length - 32), Verifier(session, code));

    private static string ReplaceCode(byte[] session, OtpChallenge c, DateTime now)
    {
        // Keep at most three keyed verifiers. A resend must never reissue an older code in this session.
        var history = c.CodeVerifier ?? [];
        while (true)
        {
            var code = RandomNumberGenerator.GetInt32(10000).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
            var verifier = Verifier(session, code);
            if (Enumerable.Range(0, c.SendCount).Any(i =>
                    CryptographicOperations.FixedTimeEquals(history.AsSpan(i * 32, 32), verifier))) continue;
            c.CodeVerifier = [..history, ..verifier];
            c.SendCount++;
            c.ExpiresAt = now + Lifetime;
            c.ResendAfter = now + Cooldown;
            return code;
        }
    }
}
