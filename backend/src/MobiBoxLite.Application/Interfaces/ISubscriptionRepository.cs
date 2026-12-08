using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Interfaces;

public interface ISubscriptionRepository
{
    Task<SubscriptionReadPage> ListAsync(SubscriptionListQuery query, CancellationToken ct);
    Task<SubscriptionReadDetail?> GetByIdAsync(int id, CancellationToken ct);
}

public sealed record SubscriptionReadPage(
    PagedResult<SubscriptionReadItem> Page, SubscriptionStatusCountsDto StatusCounts,
    IReadOnlyList<SubscriptionServiceOptionDto> ServiceOptions);

public sealed record SubscriptionReadItem(
    int SubscriptionId, string MaskedPhoneNumber, SubscriptionServiceDto Service, OperatorDto CatalogOperator,
    SubscriptionBillingOperatorDto BillingOperator, DateTime SubscribedAt, bool IsStarter, decimal TotalPaid,
    SubscriptionStatus Status);

public sealed record SubscriptionReadDetail(
    SubscriptionReadItem Item, Subscription Enrollment, IReadOnlyList<DateTime> VerificationRequests);
