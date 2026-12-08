using System.Text.Json;

namespace MobiBoxLite.Infrastructure.Persistence.Development;

// Mirrors the original frontend fixture. The enriched db.json copy also includes serviceId.
internal sealed record StarterFixture(StarterEnrollment[] Subscribers);

internal sealed record StarterEnrollment(int Id, string MaskedPhoneNumber, string ServiceName,
    int? ServiceId, string Operator, DateOnly SubscribedAt, decimal TotalPaid, string Status,
    StarterBilling? BillingDetails);

internal sealed record StarterBilling(string SubscriptionCode, string OperatorCountry, string PriceLabel,
    string Channel, DateOnly TrialEndsOn, DateOnly NextRenewalOn, int SuccessfulCharges, int FailedCharges,
    int DaysSubscribed, StarterCharge[] Charges, JsonElement Activity);

internal sealed record StarterCharge(string TransactionId, DateOnly Date, decimal Amount, string Result);
