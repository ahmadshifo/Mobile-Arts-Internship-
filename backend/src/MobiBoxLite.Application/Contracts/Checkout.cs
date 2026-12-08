using System.Text.Json.Serialization;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Contracts;

public sealed record CheckoutCarrier(int OperatorId, string Name, string CountryCode, string CountryName, string DialCode);
public sealed record CancellationCommand(string Keyword, string Shortcode);
public sealed record CheckoutOffer(int ServiceId, string ServiceName, string? Description, OperatorDto CatalogOperator,
    IReadOnlyList<CheckoutCarrier> BillingOptions, decimal Price, string Currency, BillingCycle Cycle, int TrialDays,
    string OfferVersion, string TermsVersion, CancellationCommand Cancellation);
public sealed record StartCheckout(int ServiceId, string? CountryCode, string? NationalNumber,
    bool AcceptedTerms, string? OfferVersion, string? TermsVersion);
public sealed record VerifyCheckout(string? Code);
[JsonDerivedType(typeof(PendingCheckout))]
[JsonDerivedType(typeof(VerifiedCheckout))]
public abstract record CheckoutSession(string Status);

public sealed record PendingCheckout(string Status, string MaskedPhoneNumber, int CodeLength, int AttemptsRemaining,
    DateTime ExpiresAt, DateTime ResendAvailableAt, DateTime ServerTime, bool CanResend, string ServiceName,
    decimal Price, string Currency, BillingCycle Cycle, int TrialDays) : CheckoutSession(Status);
public sealed record VerifiedCheckout(string Status = "Subscribed", string ReceiptUrl = "/api/checkout/receipt")
    : CheckoutSession(Status);
public sealed record CheckoutReceipt(string SubscriptionCode, string ServiceName, string MaskedPhoneNumber,
    DateTime? TrialEndsAt, int TrialDays, decimal Price, string Currency, BillingCycle Cycle, string WelcomeSmsStatus,
    CancellationCommand? Cancellation);
