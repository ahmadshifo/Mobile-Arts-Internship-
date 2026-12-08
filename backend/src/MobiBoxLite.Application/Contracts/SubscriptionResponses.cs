using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Contracts;

public sealed record SubscriptionPageDto(
    IReadOnlyList<SubscriptionListItemDto> Items, int TotalCount, int Page, int PageSize,
    bool HasAnySubscriptions, SubscriptionStatusCountsDto StatusCounts,
    IReadOnlyList<SubscriptionServiceOptionDto> ServiceOptions);

public sealed record SubscriptionStatusCountsDto(int All, int Active, int PendingOtp, int Failed, int Unsubscribed);

public sealed record SubscriptionServiceDto(int Id, string Name, string NameAtEnrollment, bool IsDeleted);

public sealed record SubscriptionServiceOptionDto(int Id, string Name);

public sealed record SubscriptionBillingOperatorDto(int Id, string Name, string? CountryName);

public sealed record SubscriptionListItemDto(
    int SubscriptionId, string MaskedPhoneNumber, SubscriptionServiceDto Service, OperatorDto CatalogOperator,
    SubscriptionBillingOperatorDto BillingOperator, string SubscribedAt, decimal TotalPaid, string Currency,
    SubscriptionStatus Status);

public sealed record SubscriptionDetailDto(
    int SubscriptionId, int SubscriberId, string? SubscriptionCode, string MaskedPhoneNumber, SubscriptionStatus Status,
    SubscriptionServiceDto Service, OperatorDto CatalogOperator, SubscriptionBillingOperatorDto BillingOperator,
    decimal? Price, string Currency, BillingCycle? Cycle, string? Channel, string SubscribedAt, string? TrialEndsAt,
    string? NextRenewalAt, decimal TotalPaid, int? SuccessfulCharges, int? FailedCharges, int? DaysSubscribed,
    IReadOnlyList<SubscriptionChargeDto> Charges, IReadOnlyList<SubscriptionActivityDto> Activity,
    SubscriptionCancellationDto? Cancellation, bool CanUnsubscribe, RefundableChargeDto? RefundableCharge);

public sealed record SubscriptionChargeDto(
    int ChargeId, string? TransactionId, string OccurredAt, decimal Amount, string Currency, ChargeKind Kind,
    string Result, int? OriginalChargeId, bool IsRetry, string? FailureReason);

public sealed record SubscriptionActivityDto(string Title, string OccurredAt);

public sealed record SubscriptionCancellationDto(
    string? Reason, string? OccurredAt, string? StaffActor, decimal RefundedAmount, SubscriptionChargeDto? Refund);

public sealed record RefundableChargeDto(int ChargeId, decimal Amount, string Currency);
