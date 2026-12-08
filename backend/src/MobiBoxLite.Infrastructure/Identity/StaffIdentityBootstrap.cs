using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Identity;

public sealed class StaffIdentityBootstrap(
    MobiBoxDbContext db,
    RoleManager<IdentityRole<Guid>> roles,
    UserManager<ApplicationUser> users,
    IConfiguration configuration,
    ILogger<StaffIdentityBootstrap> logger)
{
    private static readonly string[] BootstrapRoles = [StaffRoles.Admin, StaffRoles.Editor, StaffRoles.Viewer];

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            // MySQL named locks are server-wide and permit at most 64 characters.
            var databaseName = db.Database.GetDbConnection().Database.ToUpperInvariant();
            var lockName = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes($"MobiBoxLite.StaffBootstrap:{databaseName}")));
            var acquired = await db.Database.SqlQuery<int?>(
                $"SELECT GET_LOCK({lockName}, 30) AS Value").SingleAsync(cancellationToken);
            if (acquired != 1)
                throw new InvalidOperationException("Could not acquire the staff bootstrap lock. Retry API startup.");

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                foreach (var role in BootstrapRoles)
                {
                    if (await roles.RoleExistsAsync(role))
                        continue;

                    var created = await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = role });
                    EnsureSucceeded(created, "Staff bootstrap could not create a required role.");
                }

                var outcome = await BootstrapAdminAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                Report(outcome);
            }
            finally
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT RELEASE_LOCK({lockName})", CancellationToken.None);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task<BootstrapOutcome> BootstrapAdminAsync(CancellationToken cancellationToken)
    {
        var settings = configuration.GetSection("Auth:BootstrapAdmin");
        var email = settings["Email"]?.Trim();
        if (await db.Users.AnyAsync(cancellationToken))
        {
            if (string.IsNullOrEmpty(email))
                return BootstrapOutcome.ExistingStaff;

            var existing = await users.FindByEmailAsync(email);
            if (existing is null)
                return BootstrapOutcome.EmailMismatch;

            return await users.IsInRoleAsync(existing, StaffRoles.Admin)
                ? BootstrapOutcome.ExistingStaff
                : BootstrapOutcome.RoleConflict;
        }

        var fullName = settings["FullName"]?.Trim();
        var password = settings["Password"];
        if (string.IsNullOrEmpty(email) && string.IsNullOrEmpty(fullName) && string.IsNullOrEmpty(password))
            return BootstrapOutcome.ConfigurationMissing;
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(fullName) || fullName.Length > 160
            || string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException(
                "First staff Admin bootstrap requires a configured email, full name of up to 160 characters, and password.");
        }

        var id = Guid.NewGuid();
        var admin = new ApplicationUser
        {
            Id = id,
            UserName = id.ToString("N"),
            Email = email,
            FullName = fullName,
            IsEnabled = true,
            MustChangePassword = false,
            LockoutEnabled = true
        };
        EnsureSucceeded(await users.CreateAsync(admin, password),
            "First staff Admin bootstrap could not create the account. Check the email and password policy.");
        EnsureSucceeded(await users.AddToRoleAsync(admin, StaffRoles.Admin),
            "First staff Admin bootstrap could not assign the Admin role.");
        return BootstrapOutcome.Created;
    }

    private static void EnsureSucceeded(IdentityResult result, string message)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(message);
    }

    private void Report(BootstrapOutcome outcome)
    {
        switch (outcome)
        {
            case BootstrapOutcome.Created:
                logger.LogInformation("Provisioned the first staff Admin.");
                break;
            case BootstrapOutcome.ConfigurationMissing:
                logger.LogInformation("Staff roles are ready. First staff Admin provisioning awaits configuration.");
                break;
            case BootstrapOutcome.EmailMismatch:
                logger.LogWarning("The configured bootstrap email does not match an existing staff account. Staff already exist.");
                break;
            case BootstrapOutcome.RoleConflict:
                logger.LogWarning("The configured bootstrap email belongs to a staff account without the Admin role.");
                break;
        }
    }

    private enum BootstrapOutcome { Created, ExistingStaff, ConfigurationMissing, EmailMismatch, RoleConflict }
}
