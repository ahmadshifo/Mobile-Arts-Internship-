using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal sealed class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> builder)
    {
        builder.ToTable("otp_challenges", table =>
        {
            table.HasCheckConstraint("ck_otp_counts", "send_count >= 0 AND attempt_count >= 0");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("challenge_id").ValueGeneratedOnAdd();
        builder.Property(row => row.SessionDigest).HasColumnName("session_digest").HasColumnType("binary(32)").IsRequired();
        builder.Property(row => row.PhoneE164).HasColumnName("phone_e164").HasMaxLength(16).IsRequired();
        builder.Property(row => row.ServiceId).HasColumnName("service_id");
        builder.Property(row => row.BillingOperatorId).HasColumnName("billing_operator_id");
        builder.Property(row => row.PriceUsd).HasColumnName("price_usd").HasPrecision(10, 2);
        builder.Property(row => row.BillingCycle).HasColumnName("billing_cycle").HasConversion<string>().HasColumnType("enum('Daily','Weekly','Monthly')");
        builder.Property(row => row.TrialDays).HasColumnName("trial_days");
        builder.Property(row => row.OfferVersion).HasColumnName("offer_version").HasMaxLength(80).IsRequired();
        builder.Property(row => row.TermsVersion).HasColumnName("terms_version").HasMaxLength(80).IsRequired();
        builder.Property(row => row.ConsentedAt).HasColumnName("consented_at").HasColumnType("datetime(6)");
        builder.Property(row => row.CodeVerifier).HasColumnName("code_verifier").HasColumnType("varbinary(128)");
        builder.Property(row => row.SmsEnvelope).HasColumnName("sms_envelope").HasColumnType("varbinary(512)");
        builder.Property(row => row.ProviderReference).HasColumnName("provider_reference").HasMaxLength(160);
        builder.Property(row => row.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(6)");
        builder.Property(row => row.ExpiresAt).HasColumnName("expires_at").HasColumnType("datetime(6)");
        builder.Property(row => row.ResendAfter).HasColumnName("resend_after").HasColumnType("datetime(6)");
        builder.Property(row => row.SendCount).HasColumnName("send_count");
        builder.Property(row => row.AttemptCount).HasColumnName("attempt_count");
        builder.Property(row => row.InvalidatedAt).HasColumnName("invalidated_at").HasColumnType("datetime(6)");
        builder.Property(row => row.ConsumedAt).HasColumnName("consumed_at").HasColumnType("datetime(6)");
        builder.Property(row => row.SubscriptionId).HasColumnName("subscription_id");
        builder.Property(row => row.StartRequestId).HasColumnName("start_request_id");
        builder.Property(row => row.LastVerifyRequestId).HasColumnName("last_verify_request_id");
        builder.Property(row => row.CancellationKeyword).HasColumnName("cancellation_keyword").HasMaxLength(16);
        builder.Property(row => row.CancellationShortcode).HasColumnName("cancellation_shortcode").HasMaxLength(6);
        builder.HasIndex(row => row.StartRequestId).IsUnique().HasDatabaseName("ux_checkout_start_request");

        builder.HasOne<Service>().WithMany()
            .HasForeignKey(row => row.ServiceId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_otp_services");

        builder.HasOne<Operator>().WithMany()
            .HasForeignKey(row => row.BillingOperatorId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_otp_billing_operators");

        builder.HasOne<Subscription>().WithMany()
            .HasForeignKey(row => row.SubscriptionId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_otp_subscriptions");

        builder.HasIndex(row => row.SessionDigest).HasDatabaseName("ix_otp_session_digest");
    }
}
