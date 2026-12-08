namespace MobiBoxLite.Application.Contracts;

public sealed record UnsubscribeRequest(string? Reason, int? RefundChargeId);
