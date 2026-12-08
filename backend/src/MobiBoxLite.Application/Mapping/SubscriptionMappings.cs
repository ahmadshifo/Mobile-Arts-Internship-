using System.Globalization;
using System.Text.Json;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Mapping;

internal static class SubscriptionMappings
{
    private const string Currency = "USD";
    private static readonly JsonSerializerOptions ActivityJsonOptions = new(JsonSerializerDefaults.Web);

    public static SubscriptionListItemDto ToListItemDto(this SubscriptionReadItem row) => new(
        row.SubscriptionId, row.MaskedPhoneNumber, row.Service, row.CatalogOperator, row.BillingOperator,
        FormatDate(row.SubscribedAt, row.IsStarter), row.TotalPaid, Currency, row.Status);

    public static SubscriptionDetailDto ToDetailDto(this SubscriptionReadDetail detail, DateTime now,
        bool mayUnsubscribe)
    {
        var row = detail.Item;
        var enrollment = detail.Enrollment;
        var charges = enrollment.Charges.OrderByDescending(charge => charge.OccurredAt)
            .ThenByDescending(charge => charge.Id).Select(ToChargeDto).ToArray();
        var refund = enrollment.CancelledWithRefundOfChargeId is int originalId
            ? enrollment.Charges.SingleOrDefault(charge => charge.OriginalChargeId == originalId
                && charge.Kind == ChargeKind.Refund && charge.Result == ChargeResult.Succeeded)
            : null;
        var cancellation = enrollment.CancelledAt is null && enrollment.CancellationReason is null
            ? null
            : new SubscriptionCancellationDto(enrollment.CancellationReason,
                FormatDate(enrollment.CancelledAt), enrollment.CancelledBy,
                refund is null ? 0m : -refund.AmountUsd, refund is null ? null : ToChargeDto(refund));
        var canUnsubscribe = mayUnsubscribe && enrollment.Status == SubscriptionStatus.Active;
        var refundablePayment = canUnsubscribe ? enrollment.RefundablePayment() : null;

        return new SubscriptionDetailDto(
            row.SubscriptionId, enrollment.SubscriberId, enrollment.SubscriptionCode, row.MaskedPhoneNumber,
            row.Status, row.Service, row.CatalogOperator, row.BillingOperator,
            enrollment.PriceUsd, Currency, enrollment.BillingCycle, enrollment.Channel,
            FormatDate(row.SubscribedAt, row.IsStarter), FormatDate(enrollment.TrialEndsAt, row.IsStarter),
            row.Status == SubscriptionStatus.Unsubscribed ? null : FormatDate(enrollment.NextRenewalAt, row.IsStarter),
            row.TotalPaid,
            CountPayments(enrollment, ChargeResult.Succeeded, enrollment.OpeningSuccessfulCharges),
            CountPayments(enrollment, ChargeResult.Failed, enrollment.OpeningFailedCharges),
            DaysSubscribed(enrollment, now), charges, Activity(detail), cancellation, canUnsubscribe,
            refundablePayment is null ? null : new RefundableChargeDto(refundablePayment.Id, refundablePayment.AmountUsd, Currency));
    }

    private static SubscriptionChargeDto ToChargeDto(Charge charge) => new(
        charge.Id, charge.StarterTransactionId ?? charge.ProviderReference,
        FormatDate(charge.OccurredAt, charge.StarterTransactionId is not null), charge.AmountUsd, Currency,
        charge.Kind, ChargeLabel(charge), charge.OriginalChargeId, charge.IsRetry, charge.FailureReason);

    private static string ChargeLabel(Charge charge) => charge.Result switch
    {
        ChargeResult.Succeeded when charge.Kind == ChargeKind.Refund => "Refunded",
        ChargeResult.Succeeded when charge.IsRetry => "Charged (retry)",
        ChargeResult.Succeeded => "Charged",
        ChargeResult.Failed when !string.IsNullOrWhiteSpace(charge.FailureReason) => $"Failed · {charge.FailureReason}",
        _ => charge.Result.ToString()
    };

    private static int? CountPayments(Subscription enrollment, ChargeResult result, int? opening)
    {
        if (enrollment.StarterEnrollmentId.HasValue && opening is null)
            return null;

        return (opening ?? 0) + enrollment.Charges.Count(charge =>
            charge.Kind == ChargeKind.Payment && charge.Result == result);
    }

    private static int? DaysSubscribed(Subscription enrollment, DateTime now)
    {
        if (enrollment.LegacyDaysSubscribed is int recorded)
            return recorded;

        var end = enrollment.CancelledAt ?? (enrollment.Status == SubscriptionStatus.Active ? now : (DateTime?)null);
        if (end is not DateTime endedAt)
            return null;

        var elapsed = enrollment.StarterEnrollmentId.HasValue
            ? endedAt.Date - enrollment.SubscribedAt.Date
            : endedAt - enrollment.SubscribedAt;
        return Math.Max(0, elapsed.Days);
    }

    private static IReadOnlyList<SubscriptionActivityDto> Activity(SubscriptionReadDetail detail)
    {
        var enrollment = detail.Enrollment;
        var events = new List<SubscriptionActivityDto>();
        if (enrollment.LegacyActivityJson is string json)
            events.AddRange(JsonSerializer.Deserialize<SubscriptionActivityDto[]>(json, ActivityJsonOptions) ?? []);

        foreach (var requestedAt in detail.VerificationRequests)
            events.Add(new SubscriptionActivityDto("Verification code requested", FormatDate(requestedAt)));

        if (!detail.Item.IsStarter && (enrollment.SubscriptionCode is not null
            || enrollment.Status is SubscriptionStatus.Active or SubscriptionStatus.Unsubscribed))
            events.Add(new SubscriptionActivityDto("Subscription started", FormatDate(enrollment.SubscribedAt)));

        foreach (var charge in enrollment.Charges.Where(charge => charge.StarterTransactionId is null))
            events.Add(new SubscriptionActivityDto($"{charge.Kind} · {ChargeLabel(charge)}", FormatDate(charge.OccurredAt)));

        if (enrollment.CancelledAt is DateTime cancelledAt)
            events.Add(new SubscriptionActivityDto("Subscription cancelled", FormatDate(cancelledAt)));

        return events.OrderByDescending(activity => activity.OccurredAt, StringComparer.Ordinal).ToArray();
    }

    private static string FormatDate(DateTime date, bool dateOnly = false) => dateOnly
        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        : DateTime.SpecifyKind(date, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private static string? FormatDate(DateTime? date, bool dateOnly = false) =>
        date.HasValue ? FormatDate(date.Value, dateOnly) : null;
}
