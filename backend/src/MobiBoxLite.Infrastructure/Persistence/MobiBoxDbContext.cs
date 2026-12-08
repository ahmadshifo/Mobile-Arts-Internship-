using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Domain.Entities;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence.Configurations;

namespace MobiBoxLite.Infrastructure.Persistence;

public sealed class MobiBoxDbContext(DbContextOptions<MobiBoxDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Operator> Operators => Set<Operator>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Subscriber> Subscribers => Set<Subscriber>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Charge> Charges => Set<Charge>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<StaffRefreshToken> StaffRefreshTokens => Set<StaffRefreshToken>();

    // Call inside the staff write transaction to serialize with sign-in, refresh and password changes.
    internal Task<ApplicationUser?> LockStaffUserAsync(Guid userId, CancellationToken ct) =>
        Users.FromSql($"SELECT * FROM AspNetUsers WHERE Id = {userId} FOR UPDATE").SingleOrDefaultAsync(ct);

    internal Task<int> RevokeStaffSessionsAsync(Guid userId, DateTime revokedAtUtc, CancellationToken ct,
        Guid? sessionId = null)
    {
        var outstanding = StaffRefreshTokens.Where(t => t.UserId == userId && t.ConsumedAtUtc == null && t.RevokedAtUtc == null);
        if (sessionId.HasValue)
            outstanding = outstanding.Where(t => t.SessionId == sessionId.Value);
        return outstanding.ExecuteUpdateAsync(update => update.SetProperty(t => t.RevokedAtUtc, revokedAtUtc), ct);
    }

    internal Task AdjustSubscriberCountAsync(int serviceId, int change, CancellationToken ct) =>
        Services.IgnoreQueryFilters().Where(service => service.Id == serviceId)
            .ExecuteUpdateAsync(updates => updates.SetProperty(service => service.SubscriberCount,
                service => Math.Max(0, service.SubscriberCount + change)), ct);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasCharSet("utf8mb4");
        StaffIdentityConfiguration.Configure(modelBuilder);
        modelBuilder.ApplyConfiguration(new StaffRefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new OperatorConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfiguration());
        modelBuilder.ApplyConfiguration(new SubscriberConfiguration());
        modelBuilder.ApplyConfiguration(new SubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new ChargeConfiguration());
        modelBuilder.ApplyConfiguration(new OtpChallengeConfiguration());
        CatalogSeed.Configure(modelBuilder);
    }
}
