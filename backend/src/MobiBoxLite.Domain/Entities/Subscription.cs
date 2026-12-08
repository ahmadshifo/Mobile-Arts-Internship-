using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Domain.Entities;

public sealed class Subscription
{
    public int Id { get; init; }
    public int SubscriberId { get; init; }
    public Subscriber? Subscriber { get; init; }
    public required int ServiceId { get; init; }
    public required int BillingOperatorId { get; init; }
    public required SubscriptionStatus Status { get; set; }
    public string? SubscriptionCode { get; set; }
    public required string ServiceNameAtEnrollment { get; init; }
    public string? BillingCountry { get; init; }
    public decimal? PriceUsd { get; init; }
    public BillingCycle? BillingCycle { get; init; }
    public int? TrialDays { get; init; }
    public string? OfferVersion { get; init; }
    public string? TermsVersion { get; init; }
    public string? Channel { get; init; }
    public DateTime? ConsentedAt { get; init; }
    public required DateTime SubscribedAt { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public DateTime? NextRenewalAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? CancellationRequestId { get; private set; }
    public int? CancelledWithRefundOfChargeId { get; private set; }
    public bool CountedInCatalog { get; private set; }

    // Known history before the first itemized charge in a starter enrollment.
    public int? StarterEnrollmentId { get; init; }
    public decimal OpeningPaidUsd { get; init; }
    public int? OpeningSuccessfulCharges { get; init; }
    public int? OpeningFailedCharges { get; init; }
    public int? LegacyDaysSubscribed { get; init; }
    public string? LegacyActivityJson { get; init; }
    public ICollection<Charge> Charges { get; } = new List<Charge>();

    public void Activate(DateTime now)
    {
        if (Status != SubscriptionStatus.PendingOtp)
            throw new InvalidOperationException("Only pending enrollments can activate.");
        Status = SubscriptionStatus.Active;
        CountedInCatalog = true;
        SubscribedAt = now;
        SubscriptionCode = $"SUB-{now:yyyyMMdd}-{Id}";
        TrialEndsAt = TrialDays > 0 ? now.AddDays(TrialDays.Value) : null;
        NextRenewalAt = TrialEndsAt ?? now;
    }

    public void Cancel(Guid requestId, string reason, string actor, int? refundChargeId, DateTime now)
    {
        CancelledAt = now;
        CancelledBy = actor;
        CancellationReason = reason;
        CancellationRequestId = requestId;
        CancelledWithRefundOfChargeId = refundChargeId;
        StopBilling(SubscriptionStatus.Unsubscribed);
    }

    public void FailBilling() => StopBilling(SubscriptionStatus.Failed);

    private void StopBilling(SubscriptionStatus status)
    {
        Status = status;
        CountedInCatalog = false;
        NextRenewalAt = null;
    }
}
