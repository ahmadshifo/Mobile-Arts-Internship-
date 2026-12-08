using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Infrastructure.Persistence.Development;

public static class DevelopmentEnrollmentSeed
{
    // Called only by the explicit Development setup command, inside EF's migration lock.
    public static int Import(MobiBoxDbContext db, string fixturePath)
    {
        using var stream = File.OpenRead(fixturePath);
        var fixture = JsonSerializer.Deserialize<StarterFixture>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var rows = fixture?.Subscribers ?? throw new InvalidDataException("Missing subscribers array.");
        if (!rows.Select(row => row.Id).Order().SequenceEqual(Enumerable.Range(1, 14)))
            throw new InvalidDataException("Expected the original 14 distinct starter enrollment IDs (1 through 14).");

        var alreadyImported = db.Subscriptions.Where(s => s.StarterEnrollmentId != null)
            .Select(s => s.StarterEnrollmentId!.Value).ToHashSet();
        var missing = rows.Where(row => !alreadyImported.Contains(row.Id)).ToList();
        if (missing.Count == 0)
            return 0;

        var catalog = new StarterCatalog(db);
        var subscribers = db.Subscribers.Where(s => s.StarterSubscriberId != null)
            .ToDictionary(s => s.StarterSubscriberId!.Value);
        foreach (var row in missing)
        {
            // A mask is not a verified identity. Never merge two people on the strength of a matching mask.
            if (!subscribers.TryGetValue(row.Id, out var subscriber))
            {
                subscriber = new Subscriber
                {
                    StarterSubscriberId = row.Id,
                    PhoneE164 = "+120255501" + row.Id.ToString("D2", CultureInfo.InvariantCulture),
                    MaskedPhone = row.MaskedPhoneNumber
                };
            }
            db.Subscriptions.Add(CreateEnrollment(row, subscriber, catalog));
        }

        db.SaveChanges();
        return missing.Count;
    }

    private static Subscription CreateEnrollment(StarterEnrollment row, Subscriber subscriber, StarterCatalog catalog)
    {
        var details = row.BillingDetails;
        var charges = details?.Charges.Select(CreateCharge).ToList() ?? [];
        var successes = charges.Count(charge => charge.Result == ChargeResult.Succeeded);
        var failures = charges.Count(charge => charge.Result == ChargeResult.Failed);
        var opening = row.TotalPaid - charges.Where(charge => charge.Result == ChargeResult.Succeeded)
            .Sum(charge => charge.AmountUsd);
        if (opening < 0 || details?.SuccessfulCharges < successes || details?.FailedCharges < failures)
            throw new InvalidDataException($"Charge history exceeds the recorded totals for enrollment {row.Id}.");

        (decimal Price, BillingCycle Cycle)? terms = details == null ? null : ParsePrice(details.PriceLabel);
        var enrollment = new Subscription
        {
            StarterEnrollmentId = row.Id,
            Subscriber = subscriber,
            ServiceId = catalog.ServiceId(row),
            ServiceNameAtEnrollment = row.ServiceName,
            BillingOperatorId = catalog.BillingOperatorId(row.Operator),
            Status = row.Status switch
            {
                "Active" => SubscriptionStatus.Active,
                "Pending OTP" => SubscriptionStatus.PendingOtp,
                "Failed" => SubscriptionStatus.Failed,
                "Unsubscribed" => SubscriptionStatus.Unsubscribed,
                _ => throw new InvalidDataException($"Unknown starter enrollment status '{row.Status}'.")
            },
            SubscribedAt = row.SubscribedAt.ToDateTime(TimeOnly.MinValue),
            SubscriptionCode = details?.SubscriptionCode,
            BillingCountry = details?.OperatorCountry,
            PriceUsd = terms?.Price,
            BillingCycle = terms?.Cycle,
            Channel = details?.Channel,
            TrialEndsAt = details?.TrialEndsOn.ToDateTime(TimeOnly.MinValue),
            NextRenewalAt = details?.NextRenewalOn.ToDateTime(TimeOnly.MinValue),
            OpeningPaidUsd = opening,
            OpeningSuccessfulCharges = details?.SuccessfulCharges - successes,
            OpeningFailedCharges = details?.FailedCharges - failures,
            LegacyDaysSubscribed = details?.DaysSubscribed,
            LegacyActivityJson = details?.Activity.GetRawText()
        };
        foreach (var charge in charges)
            enrollment.Charges.Add(charge);
        return enrollment;
    }

    private static (decimal Price, BillingCycle Cycle) ParsePrice(string label)
    {
        var parts = label.Split(" / ", StringSplitOptions.None);
        if (parts.Length != 2 || !parts[0].StartsWith('$')
            || !decimal.TryParse(parts[0].AsSpan(1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price))
            throw new InvalidDataException($"Unsupported starter price '{label}'.");
        var cycle = parts[1] switch
        {
            "day" => BillingCycle.Daily,
            "week" => BillingCycle.Weekly,
            "month" => BillingCycle.Monthly,
            _ => throw new InvalidDataException($"Unsupported starter cycle in '{label}'.")
        };
        return (price, cycle);
    }

    private static Charge CreateCharge(StarterCharge source)
    {
        const string failurePrefix = "Failed · ";
        var result = source.Result switch
        {
            "Charged" or "Charged (retry)" => ChargeResult.Succeeded,
            var label when label.StartsWith(failurePrefix, StringComparison.Ordinal) => ChargeResult.Failed,
            _ => throw new InvalidDataException($"Unsupported result '{source.Result}' on {source.TransactionId}.")
        };
        return new Charge
        {
            StarterTransactionId = source.TransactionId,
            OccurredAt = source.Date.ToDateTime(TimeOnly.MinValue),
            Kind = ChargeKind.Payment,
            Result = result,
            AmountUsd = source.Amount,
            IsRetry = source.Result == "Charged (retry)",
            FailureReason = result == ChargeResult.Failed ? source.Result[failurePrefix.Length..] : null
        };
    }
}
