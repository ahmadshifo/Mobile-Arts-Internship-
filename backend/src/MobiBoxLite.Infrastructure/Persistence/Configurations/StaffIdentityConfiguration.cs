using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MobiBoxLite.Infrastructure.Identity;

namespace MobiBoxLite.Infrastructure.Persistence.Configurations;

internal static class StaffIdentityConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<ApplicationUser>();
        users.Property(user => user.Id).HasStaffIdentifierType();
        users.Property(user => user.UserName).IsRequired();
        users.Property(user => user.NormalizedUserName).UseCollation("utf8mb4_0900_bin").IsRequired();
        users.Property(user => user.Email).IsRequired();
        users.Property(user => user.NormalizedEmail).UseCollation("utf8mb4_0900_bin").IsRequired();
        users.Property(user => user.FullName).HasMaxLength(160).IsRequired();
        users.Property(user => user.LastLoginAtUtc).HasColumnType("datetime(6)");
        users.Property(user => user.LockoutEnd).HasColumnType("datetime(6)");
        users.HasIndex(user => user.NormalizedEmail).IsUnique();

        var roles = modelBuilder.Entity<IdentityRole<Guid>>();
        roles.Property(role => role.Id).HasStaffIdentifierType();
        roles.Property(role => role.Name).IsRequired();
        roles.Property(role => role.NormalizedName).UseCollation("utf8mb4_0900_bin").IsRequired();

        var memberships = modelBuilder.Entity<IdentityUserRole<Guid>>();
        memberships.Property(membership => membership.UserId).HasStaffIdentifierType();
        memberships.Property(membership => membership.RoleId).HasStaffIdentifierType();
        memberships.HasIndex(membership => membership.UserId).IsUnique();

        modelBuilder.Entity<IdentityUserClaim<Guid>>().Property(claim => claim.UserId).HasStaffIdentifierType();
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().Property(claim => claim.RoleId).HasStaffIdentifierType();

        var logins = modelBuilder.Entity<IdentityUserLogin<Guid>>();
        logins.Property(login => login.UserId).HasStaffIdentifierType();
        logins.Property(login => login.LoginProvider).HasMaxLength(128);
        logins.Property(login => login.ProviderKey).HasMaxLength(128);

        var tokens = modelBuilder.Entity<IdentityUserToken<Guid>>();
        tokens.Property(token => token.UserId).HasStaffIdentifierType();
        tokens.Property(token => token.LoginProvider).HasMaxLength(128);
        tokens.Property(token => token.Name).HasMaxLength(128);
    }

    public static PropertyBuilder<T> HasStaffIdentifierType<T>(this PropertyBuilder<T> property) =>
        property.HasColumnType("char(36)").HasCharSet("ascii").UseCollation("ascii_bin");
}
