namespace MobiBoxLite.Application.Interfaces;

public interface IBillingAdapter
{
    BillingPaymentResult Pay(string operationKey, int operatorId, decimal amountUsd, bool isRetry);
    string Refund(string operationKey, int operatorId, string originalReference, decimal amountUsd);
}

public sealed record BillingPaymentResult(string Reference, string? DeclineReason = null);
