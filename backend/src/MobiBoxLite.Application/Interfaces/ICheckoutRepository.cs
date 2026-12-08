using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Application.Interfaces;

public interface ICheckoutRepository
{
    Task<T> InSessionAsync<T>(byte[] digest, Func<Task<T>> action, CancellationToken ct);
    Task<Service?> AvailableServiceAsync(int id, bool lockForCheckout, CancellationToken ct);
    Task<List<Operator>> CarriersAsync(CancellationToken ct);
    Task<OtpChallenge?> ChallengeAsync(byte[] digest, CancellationToken ct);
    Task<Subscription> EnrollmentAsync(int id, CancellationToken ct);
    Task<Subscriber> GetOrCreateSubscriberAsync(string phone, string mask, CancellationToken ct);
    Task<bool> RecentlySentAsync(string phone, DateTime now, CancellationToken ct);
    Task AddPendingAsync(Subscription enrollment, OtpChallenge challenge, CancellationToken ct);
    Task IncrementSubscriberCountAsync(int serviceId, CancellationToken ct);
}

public interface ICheckoutSms
{
    byte[] PrepareMessage(string phone, string code);
}
