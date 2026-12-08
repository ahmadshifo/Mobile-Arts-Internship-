using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Domain.Entities;

public sealed class OtpChallenge
{
    public int Id { get; init; }
    public required byte[] SessionDigest { get; set; }
    public required string PhoneE164 { get; init; }
    public required int ServiceId { get; init; }
    public required int BillingOperatorId { get; init; }
    public required decimal PriceUsd { get; init; }
    public required BillingCycle BillingCycle { get; init; }
    public required int TrialDays { get; init; }
    public required string OfferVersion { get; init; }
    public required string TermsVersion { get; init; }
    public required DateTime ConsentedAt { get; init; }
    public byte[]? CodeVerifier { get; set; }
    public byte[]? SmsEnvelope { get; set; }
    public string? ProviderReference { get; set; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime ExpiresAt { get; set; }
    public required DateTime ResendAfter { get; set; }
    public int SendCount { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? InvalidatedAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public int? SubscriptionId { get; set; }
    public Guid? StartRequestId { get; init; }
    public Guid? LastVerifyRequestId { get; set; }
    public string? CancellationKeyword { get; init; }
    public string? CancellationShortcode { get; init; }
}
