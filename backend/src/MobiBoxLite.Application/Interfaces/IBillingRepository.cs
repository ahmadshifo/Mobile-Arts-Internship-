using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Application.Interfaces;

public interface IBillingRepository
{
    Task<List<int>> DueEnrollmentIdsAsync(DateTime now, CancellationToken ct);
    Task<T> WithEnrollmentLockAsync<T>(int id, Func<Subscription, T> action, CancellationToken ct);
}
