using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Identity;

internal sealed class StaffUserStore(MobiBoxDbContext db, IdentityErrorDescriber errors,
    [FromKeyedServices(AuthService.ClockKey)] TimeProvider clock)
    : UserStore<ApplicationUser, IdentityRole<Guid>, MobiBoxDbContext, Guid>(db, errors)
{
    public override async Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        if (user.IsEnabled)
            return await base.UpdateAsync(user, cancellationToken);

        await using var transaction = Context.Database.CurrentTransaction is null
            ? await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : null;
        // Identity's successful user UPDATE holds the same row lock used by refresh until commit.
        var result = await base.UpdateAsync(user, cancellationToken);
        if (!result.Succeeded) return result;

        await Context.RevokeStaffSessionsAsync(user.Id, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
