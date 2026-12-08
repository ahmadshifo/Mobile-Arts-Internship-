using System.Data;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Domain.Exceptions;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Repositories;

public sealed class BillingRepository(MobiBoxDbContext db) : IBillingRepository
{
    public Task<List<int>> DueEnrollmentIdsAsync(DateTime now, CancellationToken ct) =>
        db.Subscriptions.AsNoTracking().Where(enrollment =>
                enrollment.Status == SubscriptionStatus.Active && enrollment.StarterEnrollmentId == null
                && enrollment.ConsentedAt != null && enrollment.PriceUsd > 0m && enrollment.BillingCycle != null
                && enrollment.NextRenewalAt <= now)
            .OrderBy(enrollment => enrollment.Id).Select(enrollment => enrollment.Id).ToListAsync(ct);

    public async Task<T> WithEnrollmentLockAsync<T>(int id, Func<Subscription, T> action, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Renewal and cancellation both hold this row until the ledger and enrollment commit.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT subscription_id FROM subscriptions WHERE subscription_id = {id} FOR UPDATE", ct);
        var enrollment = await db.Subscriptions.Include(row => row.Charges).SingleOrDefaultAsync(row => row.Id == id, ct)
            ?? throw new NotFoundException($"Subscription {id} was not found.");

        var wasCounted = enrollment.CountedInCatalog;
        var result = action(enrollment);
        if (wasCounted && !enrollment.CountedInCatalog)
            await db.AdjustSubscriberCountAsync(enrollment.ServiceId, -1, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return result;
    }
}
