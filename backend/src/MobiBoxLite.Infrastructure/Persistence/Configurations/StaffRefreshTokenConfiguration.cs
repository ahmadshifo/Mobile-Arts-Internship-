using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Infrastructure.Identity;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal sealed class StaffRefreshTokenConfiguration : IEntityTypeConfiguration<StaffRefreshToken>
{
    public void Configure(EntityTypeBuilder<StaffRefreshToken> builder)
    {
        builder.ToTable("staff_refresh_tokens", table =>
        {
            table.HasCheckConstraint("ck_staff_refresh_expiry", "expires_at_utc > issued_at_utc");
            table.HasCheckConstraint("ck_staff_refresh_generation", "generation >= 0");
        });

        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(token => token.UserId).HasColumnName("user_id").HasStaffIdentifierType();
        builder.Property(token => token.SessionId).HasColumnName("session_id").HasStaffIdentifierType();
        builder.Property(token => token.Generation).HasColumnName("generation");
        builder.Property(token => token.TokenDigest)
            .HasColumnName("token_digest").HasColumnType("binary(32)").IsRequired();
        builder.Property(token => token.IssuedAtUtc).HasColumnName("issued_at_utc").HasColumnType("datetime(6)");
        builder.Property(token => token.ExpiresAtUtc).HasColumnName("expires_at_utc").HasColumnType("datetime(6)");
        builder.Property(token => token.ConsumedAtUtc).HasColumnName("consumed_at_utc").HasColumnType("datetime(6)");
        builder.Property(token => token.RevokedAtUtc).HasColumnName("revoked_at_utc").HasColumnType("datetime(6)");

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_staff_refresh_users");
        builder.HasIndex(token => token.TokenDigest).IsUnique().HasDatabaseName("ux_staff_refresh_token_digest");
        builder.HasIndex(token => new { token.UserId, token.SessionId, token.Generation })
            .IsUnique().HasDatabaseName("ux_staff_refresh_session_generation");
    }
}
