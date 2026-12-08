using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface ISubscriptionManager
{
    Task<SubscriptionPageDto> ListAsync(SubscriptionListQuery query, CancellationToken ct);
    Task<SubscriptionDetailDto> GetByIdAsync(int id, bool canUnsubscribe, CancellationToken ct);
    Task<SubscriptionDetailDto> UnsubscribeAsync(int id, Guid requestId, string actor, UnsubscribeRequest request, CancellationToken ct);
}
