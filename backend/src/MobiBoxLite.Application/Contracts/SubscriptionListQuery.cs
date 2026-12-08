namespace MobiBoxLite.Application.Contracts;

public sealed record SubscriptionListQuery(
    string? Phone = null, int? ServiceId = null, string? Status = null, int Page = 1, int PageSize = 8);
