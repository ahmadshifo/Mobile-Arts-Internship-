using System.Data;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Infrastructure.Persistence;
using MySqlConnector;

namespace MobiBoxLite.Infrastructure.Repositories;

public sealed class CheckoutRepository(MobiBoxDbContext db) : ICheckoutRepository
{
    public async Task<T> InSessionAsync<T>(byte[] digest, Func<Task<T>> action, CancellationToken ct)
    {
        // A new session has no row to lock yet. Hold this connection's session lock through commit.
        var name = Convert.ToHexString(digest);
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var acquired = await db.Database.SqlQuery<int>($"SELECT GET_LOCK({name}, 5) AS Value").SingleAsync(ct);
            if (acquired != 1)
                throw new CheckoutException(503, "checkout_busy", "Retry the checkout request.", retryAfter: 1);
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                var result = await action();
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 } sql
                && sql.Message.Contains("ux_checkout_start_request", StringComparison.OrdinalIgnoreCase))
            {
                throw new CheckoutException(409, "request_conflict", "This start request has already been used.");
            }
            finally
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT RELEASE_LOCK({name})", CancellationToken.None);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public async Task<Service?> AvailableServiceAsync(int id, bool lockForCheckout, CancellationToken ct)
    {
        if (lockForCheckout)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT service_id FROM services WHERE service_id={id} FOR UPDATE", ct);
        return await db.Services.AsNoTracking().Include(s => s.Operator)
            .SingleOrDefaultAsync(s => s.Id == id && s.Status == ServiceStatus.Active, ct);
    }

    public Task<List<Operator>> CarriersAsync(CancellationToken ct) =>
        db.Operators.AsNoTracking().OrderBy(op => op.Id).ToListAsync(ct);

    public Task<OtpChallenge?> ChallengeAsync(byte[] digest, CancellationToken ct) =>
        db.OtpChallenges.SingleOrDefaultAsync(c => c.SessionDigest == digest && c.StartRequestId != null, ct);

    public Task<Subscription> EnrollmentAsync(int id, CancellationToken ct) =>
        db.Subscriptions.Include(s => s.Subscriber).SingleAsync(s => s.Id == id, ct);

    public Task IncrementSubscriberCountAsync(int serviceId, CancellationToken ct) =>
        db.AdjustSubscriberCountAsync(serviceId, 1, ct);

    public async Task<Subscriber> GetOrCreateSubscriberAsync(string phone, string mask, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO subscribers (phone_e164, masked_phone) VALUES ({phone}, {mask}) ON DUPLICATE KEY UPDATE subscriber_id=subscriber_id", ct);
        return await db.Subscribers.SingleAsync(s => s.PhoneE164 == phone, ct);
    }

    public Task<bool> RecentlySentAsync(string phone, DateTime now, CancellationToken ct) =>
        db.OtpChallenges.AnyAsync(c => c.PhoneE164 == phone && c.ResendAfter > now, ct);

    public async Task AddPendingAsync(Subscription enrollment, OtpChallenge challenge, CancellationToken ct)
    {
        db.Subscriptions.Add(enrollment);
        await db.SaveChangesAsync(ct);
        challenge.SubscriptionId = enrollment.Id;
        db.OtpChallenges.Add(challenge);
        await db.SaveChangesAsync(ct);
    }
}
