using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.ToTable("subscriptions", table =>
        {
            table.HasCheckConstraint("ck_subscriptions_opening", "opening_paid_usd >= 0 AND opening_successful_charges >= 0 AND opening_failed_charges >= 0");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("subscription_id").ValueGeneratedOnAdd();
        builder.Property(row => row.SubscriberId).HasColumnName("subscriber_id");
        builder.Property(row => row.ServiceId).HasColumnName("service_id");
        builder.Property(row => row.BillingOperatorId).HasColumnName("billing_operator_id");
        builder.Property(row => row.Status).HasColumnName("status").HasConversion<string>().HasColumnType("enum('Active','PendingOtp','Failed','Unsubscribed')");
        builder.Property(row => row.SubscriptionCode).HasColumnName("subscription_code").HasMaxLength(64);
        builder.Property(row => row.ServiceNameAtEnrollment).HasColumnName("service_name_at_enrollment").HasColumnType("text").IsRequired();
        builder.Property(row => row.BillingCountry).HasColumnName("billing_country").HasMaxLength(80);
        builder.Property(row => row.PriceUsd).HasColumnName("price_usd").HasPrecision(10, 2);
        builder.Property(row => row.BillingCycle).HasColumnName("billing_cycle").HasConversion<string>().HasColumnType("enum('Daily','Weekly','Monthly')");
        builder.Property(row => row.TrialDays).HasColumnName("trial_days");
        builder.Property(row => row.OfferVersion).HasColumnName("offer_version").HasMaxLength(80);
        builder.Property(row => row.TermsVersion).HasColumnName("terms_version").HasMaxLength(80);
        builder.Property(row => row.Channel).HasColumnName("channel").HasMaxLength(80);
        builder.Property(row => row.ConsentedAt).HasColumnName("consented_at").HasColumnType("datetime(6)");
        builder.Property(row => row.SubscribedAt).HasColumnName("subscribed_at").HasColumnType("datetime(6)");
        builder.Property(row => row.TrialEndsAt).HasColumnName("trial_ends_at").HasColumnType("datetime(6)");
        builder.Property(row => row.NextRenewalAt).HasColumnName("next_renewal_at").HasColumnType("datetime(6)");
        builder.Property(row => row.CancelledAt).HasColumnName("cancelled_at").HasColumnType("datetime(6)");
        builder.Property(row => row.CancelledBy).HasColumnName("cancelled_by").HasMaxLength(255);
        builder.Property(row => row.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(255);
        builder.Property(row => row.CancellationRequestId).HasColumnName("cancellation_request_id");
        builder.Property(row => row.CancelledWithRefundOfChargeId).HasColumnName("cancelled_with_refund_of_charge_id");
        builder.Property(row => row.CountedInCatalog).HasColumnName("counted_in_catalog").HasDefaultValue(false);
        builder.Property(row => row.StarterEnrollmentId).HasColumnName("starter_enrollment_id");
        builder.Property(row => row.OpeningPaidUsd).HasColumnName("opening_paid_usd").HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(row => row.OpeningSuccessfulCharges).HasColumnName("opening_successful_charges");
        builder.Property(row => row.OpeningFailedCharges).HasColumnName("opening_failed_charges");
        builder.Property(row => row.LegacyDaysSubscribed).HasColumnName("legacy_days_subscribed");
        builder.Property(row => row.LegacyActivityJson).HasColumnName("legacy_activity").HasColumnType("json");

        builder.HasOne(row => row.Subscriber).WithMany()
            .HasForeignKey(row => row.SubscriberId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_subscriptions_subscribers");

        builder.HasOne<Service>().WithMany()
            .HasForeignKey(row => row.ServiceId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_subscriptions_services");

        builder.HasOne<Operator>().WithMany()
            .HasForeignKey(row => row.BillingOperatorId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_subscriptions_billing_operators");

        builder.HasIndex(row => row.StarterEnrollmentId).IsUnique().HasDatabaseName("ux_subscriptions_starter");
        builder.HasIndex(row => row.SubscriptionCode).IsUnique().HasDatabaseName("ux_subscriptions_code");
        builder.HasIndex(row => new { row.Status, row.NextRenewalAt }).HasDatabaseName("ix_subscriptions_billing_due");
    }
}
