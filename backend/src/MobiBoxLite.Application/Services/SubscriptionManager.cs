using FluentValidation;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Mapping;
using MobiBoxLite.Domain.Exceptions;

namespace MobiBoxLite.Application.Services;

public sealed class SubscriptionManager(
    ISubscriptionRepository subscriptions, IValidator<SubscriptionListQuery> listValidator, TimeProvider clock, BillingManager billing)
    : ISubscriptionManager
{
    public async Task<SubscriptionPageDto> ListAsync(SubscriptionListQuery query, CancellationToken ct)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);
        var digits = query.Phone is null ? null : new string(query.Phone.Where(char.IsAsciiDigit).ToArray());
        var result = await subscriptions.ListAsync(query with { Phone = digits }, ct);
        var page = result.Page;
        return new SubscriptionPageDto(
            page.Items.Select(row => row.ToListItemDto()).ToArray(), page.TotalCount, page.Page, page.PageSize,
            result.ServiceOptions.Count > 0, result.StatusCounts, result.ServiceOptions);
    }

    public async Task<SubscriptionDetailDto> GetByIdAsync(int id, bool canUnsubscribe, CancellationToken ct)
    {
        var detail = await subscriptions.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Subscription {id} was not found.");
        return detail.ToDetailDto(clock.GetUtcNow().UtcDateTime, canUnsubscribe);
    }

    public async Task<SubscriptionDetailDto> UnsubscribeAsync(int id, Guid requestId, string actor,
        UnsubscribeRequest request, CancellationToken ct)
    {
        await billing.UnsubscribeAsync(id, requestId, actor, request, ct);
        return await GetByIdAsync(id, false, ct);
    }
}
