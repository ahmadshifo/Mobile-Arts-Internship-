using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Domain.Enums;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Repositories;

public sealed class SubscriptionRepository(MobiBoxDbContext db) : ISubscriptionRepository
{
    // Only select sanitized display masks. The fallback exposes the same three digits used for search.
    private const string StoredMaskPattern = @"^[+][1-9][0-9]{0,2} [0-9]{1,2} ••• [0-9]{3}$";
    private const string E164Pattern = @"^[+][1-9][0-9]{6,14}$";

    public async Task<SubscriptionReadPage> ListAsync(SubscriptionListQuery query, CancellationToken ct)
    {
        // Keep counts, options and page rows on the same MySQL snapshot.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var rows = HistoryRows();
        if (!string.IsNullOrEmpty(query.Phone))
        {
            var digits = query.Phone;
            rows = rows.Where(row =>
                row.MaskedPhoneNumber.Replace("+", "").Replace(" ", "").Replace("•", "").Contains(digits));
        }

        if (query.ServiceId is int serviceId)
            rows = rows.Where(row => row.Enrollment.ServiceId == serviceId);

        var counts = await rows.GroupBy(row => row.Enrollment.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, ct);
        var statusCounts = new SubscriptionStatusCountsDto(
            counts.Values.Sum(),
            counts.GetValueOrDefault(SubscriptionStatus.Active),
            counts.GetValueOrDefault(SubscriptionStatus.PendingOtp),
            counts.GetValueOrDefault(SubscriptionStatus.Failed),
            counts.GetValueOrDefault(SubscriptionStatus.Unsubscribed));

        var total = statusCounts.All;
        if (!string.IsNullOrEmpty(query.Status))
        {
            var status = Enum.Parse<SubscriptionStatus>(query.Status);
            rows = rows.Where(row => row.Enrollment.Status == status);
            total = counts.GetValueOrDefault(status);
        }

        var offset = ((long)query.Page - 1) * query.PageSize;
        IReadOnlyList<SubscriptionReadItem> items = [];
        if (offset < total)
        {
            items = await ProjectItems(rows.OrderBy(row => row.Enrollment.Id)
                .Skip((int)offset).Take(query.PageSize)).ToListAsync(ct);
        }

        var options = await db.Services.IgnoreQueryFilters().AsNoTracking()
            .Where(service => db.Subscriptions.Any(enrollment => enrollment.ServiceId == service.Id))
            .OrderBy(service => service.Id)
            .Select(service => new SubscriptionServiceOptionDto(service.Id, service.Name))
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);
        return new SubscriptionReadPage(
            new PagedResult<SubscriptionReadItem>(items, total, query.Page, query.PageSize), statusCounts, options);
    }

    public async Task<SubscriptionReadDetail?> GetByIdAsync(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var item = await ProjectItems(HistoryRows().Where(row => row.Enrollment.Id == id)).SingleOrDefaultAsync(ct);
        if (item is null)
            return null;

        var enrollment = await db.Subscriptions.AsNoTracking().Include(row => row.Charges)
            .SingleAsync(row => row.Id == id, ct);
        var verificationRequests = await db.OtpChallenges.AsNoTracking()
            .Where(challenge => challenge.SubscriptionId == id)
            .Select(challenge => challenge.CreatedAt)
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);
        return new SubscriptionReadDetail(item, enrollment, verificationRequests);
    }

    private IQueryable<HistoryRow> HistoryRows() =>
        from enrollment in db.Subscriptions.AsNoTracking()
        join subscriber in db.Subscribers on enrollment.SubscriberId equals subscriber.Id
        // Historical enrollments keep their service even after it leaves the Services catalog.
        join service in db.Services.IgnoreQueryFilters() on enrollment.ServiceId equals service.Id
        join owner in db.Operators on service.OperatorId equals owner.Id
        join biller in db.Operators on enrollment.BillingOperatorId equals biller.Id
        select new HistoryRow
        {
            Enrollment = enrollment,
            Service = service,
            CatalogOperator = owner,
            BillingOperator = biller,
            MaskedPhoneNumber = subscriber.MaskedPhone != null && Regex.IsMatch(subscriber.MaskedPhone, StoredMaskPattern)
                ? subscriber.MaskedPhone
                : Regex.IsMatch(subscriber.PhoneE164, E164Pattern)
                    ? "••• " + subscriber.PhoneE164.Substring(subscriber.PhoneE164.Length - 3)
                    : "•••"
        };

    private static IQueryable<SubscriptionReadItem> ProjectItems(IQueryable<HistoryRow> rows) =>
        rows.Select(row => new SubscriptionReadItem(
            row.Enrollment.Id, row.MaskedPhoneNumber,
            new SubscriptionServiceDto(row.Service.Id, row.Service.Name, row.Enrollment.ServiceNameAtEnrollment,
                row.Service.DeletedAt.HasValue),
            new OperatorDto(row.CatalogOperator.Id, row.CatalogOperator.Name),
            new SubscriptionBillingOperatorDto(row.BillingOperator.Id, row.BillingOperator.Name, row.Enrollment.BillingCountry),
            row.Enrollment.SubscribedAt, row.Enrollment.StarterEnrollmentId.HasValue,
            row.Enrollment.OpeningPaidUsd + row.Enrollment.Charges
                .Where(charge => charge.Result == ChargeResult.Succeeded).Sum(charge => charge.AmountUsd),
            row.Enrollment.Status));

    private sealed class HistoryRow
    {
        public required Subscription Enrollment { get; init; }
        public required Service Service { get; init; }
        public required Operator CatalogOperator { get; init; }
        public required Operator BillingOperator { get; init; }
        public required string MaskedPhoneNumber { get; init; }
    }
}
