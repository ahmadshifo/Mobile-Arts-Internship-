using FluentValidation;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Domain.Exceptions;

namespace MobiBoxLite.Application.Services;

public sealed class BillingManager(
    IBillingRepository store, IBillingAdapter adapter, TimeProvider clock, IValidator<UnsubscribeRequest> validator)
{
    public async Task<int> RunDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var attempted = 0;
        foreach (var id in await store.DueEnrollmentIdsAsync(now, ct))
        {
            if (await store.WithEnrollmentLockAsync(id, enrollment => TryBill(enrollment, now), ct))
                attempted++;
        }
        return attempted;
    }

    // Call under the enrollment write transaction. Checkout calls this for the newly verified enrollment.
    internal bool TryBill(Subscription enrollment, DateTime now)
    {
        if (!enrollment.IsDue(now))
            return false;

        var latest = enrollment.Charges.Where(charge => charge.BillingPeriodAt.HasValue).MaxBy(charge => charge.Id);
        var isRetry = latest is { Result: ChargeResult.Failed, IsRetry: false };
        var period = isRetry ? latest!.BillingPeriodAt!.Value : enrollment.NextRenewalAt!.Value;
        var key = FormattableString.Invariant($"PAY-{enrollment.Id}-{period.Ticks}-{(isRetry ? 2 : 1)}");
        var payment = adapter.Pay(key, enrollment.BillingOperatorId, enrollment.PriceUsd!.Value, isRetry);
        enrollment.Charges.Add(new Charge
        {
            SubscriptionId = enrollment.Id, BillingOperationKey = key, BillingPeriodAt = period,
            ProviderReference = payment.Reference, OccurredAt = now, Kind = ChargeKind.Payment,
            AmountUsd = enrollment.PriceUsd.Value, IsRetry = isRetry, FailureReason = payment.DeclineReason,
            Result = payment.DeclineReason is null ? ChargeResult.Succeeded : ChargeResult.Failed
        });

        if (payment.DeclineReason is null)
            enrollment.NextRenewalAt = SubscriptionBillingRules.NextDue(enrollment, period, now);
        else if (isRetry)
            enrollment.FailBilling();
        else
            enrollment.NextRenewalAt = now.AddDays(1);

        return true;
    }

    public async Task UnsubscribeAsync(int id, Guid requestId, string actor, UnsubscribeRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await store.WithEnrollmentLockAsync(id, enrollment =>
        {
            if (enrollment.CancellationRequestId == requestId)
            {
                if (enrollment.CancelledBy != actor || enrollment.CancellationReason != request.Reason
                    || enrollment.CancelledWithRefundOfChargeId != request.RefundChargeId)
                    throw new ConflictException("This idempotency key was used with different cancellation details.");
                return false;
            }

            if (enrollment.Status != SubscriptionStatus.Active)
                throw new ConflictException("Only active subscriptions can be unsubscribed.");

            var now = clock.GetUtcNow().UtcDateTime;
            if (request.RefundChargeId is int chargeId)
            {
                var payment = enrollment.RefundablePayment();
                if (payment is null || payment.Id != chargeId)
                    throw new ConflictException("The selected payment is no longer eligible for a refund.");

                var key = FormattableString.Invariant($"REF-{enrollment.Id}-{payment.Id}");
                var reference = adapter.Refund(key, enrollment.BillingOperatorId, payment.ProviderReference!, payment.AmountUsd);
                enrollment.Charges.Add(new Charge
                {
                    SubscriptionId = enrollment.Id, OriginalChargeId = payment.Id, ProviderReference = reference,
                    BillingOperationKey = key, OccurredAt = now, Kind = ChargeKind.Refund,
                    Result = ChargeResult.Succeeded, AmountUsd = -payment.AmountUsd
                });
            }

            enrollment.Cancel(requestId, request.Reason!, actor, request.RefundChargeId, now);
            return true;
        }, ct);
    }
}
