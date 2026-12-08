using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Domain.Entities;

public sealed class Charge
{
    public int Id { get; init; }
    public int SubscriptionId { get; init; }
    public int? OriginalChargeId { get; init; }
    public string? StarterTransactionId { get; init; }
    public string? ProviderReference { get; set; }
    public string? BillingOperationKey { get; init; }
    public DateTime? BillingPeriodAt { get; init; }
    public required DateTime OccurredAt { get; init; }
    public required ChargeKind Kind { get; init; }
    public required ChargeResult Result { get; set; }
    // Signed USD: positive for a payment, negative for a refund. Only successes settle.
    public required decimal AmountUsd { get; init; }
    public bool IsRetry { get; init; }
    public string? FailureReason { get; set; }
}
