using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal sealed class ChargeConfiguration : IEntityTypeConfiguration<Charge>
{
    public void Configure(EntityTypeBuilder<Charge> builder)
    {
        builder.ToTable("charges", table =>
        {
            table.HasCheckConstraint("ck_charges_amount", "(kind = 'Payment' AND amount_usd >= 0) OR (kind = 'Refund' AND amount_usd <= 0)");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("charge_id").ValueGeneratedOnAdd();
        builder.Property(row => row.SubscriptionId).HasColumnName("subscription_id");
        builder.Property(row => row.OriginalChargeId).HasColumnName("original_charge_id");
        builder.Property(row => row.StarterTransactionId).HasColumnName("starter_transaction_id").HasMaxLength(64);
        builder.Property(row => row.ProviderReference).HasColumnName("provider_reference").HasMaxLength(160);
        builder.Property(row => row.BillingOperationKey).HasColumnName("billing_operation_key").HasMaxLength(80);
        builder.Property(row => row.BillingPeriodAt).HasColumnName("billing_period_at").HasColumnType("datetime(6)");
        builder.Property(row => row.OccurredAt).HasColumnName("occurred_at").HasColumnType("datetime(6)");
        builder.Property(row => row.Kind).HasColumnName("kind").HasConversion<string>().HasColumnType("enum('Payment','Refund')");
        builder.Property(row => row.Result).HasColumnName("result").HasConversion<string>().HasColumnType("enum('Pending','Succeeded','Failed')");
        builder.Property(row => row.AmountUsd).HasColumnName("amount_usd").HasPrecision(10, 2);
        builder.Property(row => row.IsRetry).HasColumnName("is_retry");
        builder.Property(row => row.FailureReason).HasColumnName("failure_reason").HasMaxLength(255);

        builder.HasOne<Subscription>().WithMany(enrollment => enrollment.Charges)
            .HasForeignKey(row => row.SubscriptionId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_charges_subscriptions");

        builder.HasOne<Charge>().WithMany()
            .HasForeignKey(row => row.OriginalChargeId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_charges_original");

        builder.HasIndex(row => row.StarterTransactionId).IsUnique().HasDatabaseName("ux_charges_starter_transaction");
        builder.HasIndex(row => row.BillingOperationKey).IsUnique().HasDatabaseName("ux_charges_billing_operation");
    }
}
