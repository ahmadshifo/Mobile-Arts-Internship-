using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Domain.Entities;

public static class SubscriptionBillingRules
{
    public static bool IsDue(this Subscription enrollment, DateTime now) =>
        enrollment.Status == SubscriptionStatus.Active && enrollment.StarterEnrollmentId is null
        && enrollment.ConsentedAt.HasValue && enrollment.PriceUsd > 0m && enrollment.BillingCycle.HasValue
        && enrollment.NextRenewalAt <= now;

    public static DateTime NextDue(Subscription enrollment, DateTime period, DateTime now)
    {
        if (enrollment.BillingCycle == BillingCycle.Monthly)
        {
            var firstDue = enrollment.TrialEndsAt ?? enrollment.SubscribedAt;
            var month = (now.Year - firstDue.Year) * 12 + now.Month - firstDue.Month;
            var candidate = firstDue.AddMonths(month);
            return candidate > now ? candidate : firstDue.AddMonths(month + 1);
        }

        var interval = enrollment.BillingCycle == BillingCycle.Weekly ? TimeSpan.FromDays(7) : TimeSpan.FromDays(1);
        var periods = (now - period).Ticks / interval.Ticks;
        return period.AddTicks((periods + 1) * interval.Ticks);
    }

    public static Charge? RefundablePayment(this Subscription enrollment)
    {
        if (enrollment.Status != SubscriptionStatus.Active)
            return null;

        var latest = enrollment.Charges
            .Where(charge => charge.Kind == ChargeKind.Payment && charge.Result == ChargeResult.Succeeded)
            .OrderByDescending(charge => charge.OccurredAt).ThenByDescending(charge => charge.Id).FirstOrDefault();

        if (latest is null || latest.StarterTransactionId is not null || latest.BillingOperationKey is null
            || string.IsNullOrEmpty(latest.ProviderReference) || latest.AmountUsd <= 0m)
            return null;

        var balance = enrollment.OpeningPaidUsd
            + enrollment.Charges.Where(charge => charge.Result == ChargeResult.Succeeded).Sum(charge => charge.AmountUsd);
        return latest.AmountUsd <= balance && !enrollment.Charges.Any(charge =>
                charge.Kind == ChargeKind.Refund && charge.OriginalChargeId == latest.Id && charge.Result != ChargeResult.Failed)
            ? latest : null;
    }
}
