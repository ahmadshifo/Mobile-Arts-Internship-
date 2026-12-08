using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Domain.Entities;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal sealed class SubscriberConfiguration : IEntityTypeConfiguration<Subscriber>
{
    public void Configure(EntityTypeBuilder<Subscriber> builder)
    {
        builder.ToTable("subscribers");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("subscriber_id").ValueGeneratedOnAdd();
        builder.Property(row => row.PhoneE164).HasColumnName("phone_e164").HasMaxLength(16).IsRequired();
        builder.Property(row => row.MaskedPhone).HasColumnName("masked_phone").HasMaxLength(32);
        builder.Property(row => row.PhoneVerifiedAt).HasColumnName("phone_verified_at").HasColumnType("datetime(6)");
        builder.Property(row => row.StarterSubscriberId).HasColumnName("starter_subscriber_id");

        builder.HasIndex(row => row.PhoneE164).IsUnique().HasDatabaseName("ux_subscribers_phone");
        builder.HasIndex(row => row.StarterSubscriberId).IsUnique().HasDatabaseName("ux_subscribers_starter");
    }
}
