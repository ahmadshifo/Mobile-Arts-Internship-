using System.Data;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;
using MobiBoxLite.Domain.Exceptions;
using MobiBoxLite.Infrastructure.Persistence;
using MySqlConnector;

namespace MobiBoxLite.Infrastructure.Identity;

internal sealed class StaffUserService(
    MobiBoxDbContext db,
    UserManager<ApplicationUser> users,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRoleRequest> roleValidator,
    IValidator<UpdateUserStatusRequest> statusValidator) : IStaffUserService
{
    private const string DuplicateEmail = "A staff account with that email already exists.";

    public async Task<IReadOnlyList<StaffUser>> ListAsync(CancellationToken ct)
    {
        var memberships = from membership in db.UserRoles
                          join role in db.Roles on membership.RoleId equals role.Id
                          select new { membership.UserId, role.Name };
        return await (from user in db.Users.AsNoTracking()
                      join membership in memberships on user.Id equals membership.UserId into roles
                      from role in roles.DefaultIfEmpty()
                      orderby user.NormalizedEmail, user.Id
                      select new StaffUser(user.Id, user.Email!, user.FullName, EffectiveRole(role.Name),
                          user.IsEnabled, user.MustChangePassword, AsUtc(user.LastLoginAtUtc))).ToListAsync(ct);
    }

    public async Task<StaffUser> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        request = request with { Email = request.Email?.Trim(), FullName = request.FullName?.Trim() };
        await createValidator.ValidateAndThrowAsync(request, ct);

        var id = Guid.NewGuid();
        var user = new ApplicationUser
        {
            Id = id, UserName = id.ToString("N"),
            Email = request.Email!, FullName = request.FullName!,
            IsEnabled = true, MustChangePassword = true
        };

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            EnsureCreated(await users.CreateAsync(user, request.InitialPassword!));
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 } mysql &&
            (mysql.Message.EndsWith(".EmailIndex'", StringComparison.OrdinalIgnoreCase)
             || mysql.Message.EndsWith("'EmailIndex'", StringComparison.OrdinalIgnoreCase)))
        {
            // Concurrent creates can both pass Identity's lookup. MySQL decides which one commits.
            throw new ConflictException(DuplicateEmail, ex);
        }

        var role = request.Role!;
        EnsureUpdated(await users.AddToRoleAsync(user, role));
        await tx.CommitAsync(ct);
        return ToStaffUser(user, role);
    }

    public async Task<StaffUser> UpdateRoleAsync(Guid id, Guid actorId, UpdateUserRoleRequest request, CancellationToken ct)
    {
        await roleValidator.ValidateAndThrowAsync(request, ct);
        var role = request.Role!;
        if (id == actorId && role != StaffRoles.Admin)
            throw new StaffManagementForbiddenException("You cannot remove your own Admin role.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var user = await GetForUpdateAsync(id, ct);
        var currentRole = (await users.GetRolesAsync(user)).SingleOrDefault();
        if (currentRole != role)
        {
            // Save the removal before adding the replacement to respect the unique UserId index.
            if (currentRole is not null)
                EnsureUpdated(await users.RemoveFromRoleAsync(user, currentRole));
            EnsureUpdated(await users.AddToRoleAsync(user, role));
        }

        await tx.CommitAsync(ct);
        return ToStaffUser(user, role);
    }

    public async Task<StaffUser> UpdateStatusAsync(Guid id, Guid actorId, UpdateUserStatusRequest request, CancellationToken ct)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);
        var enabled = request.IsEnabled!.Value;
        if (id == actorId && !enabled)
            throw new StaffManagementForbiddenException("You cannot disable your own staff account.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var user = await GetForUpdateAsync(id, ct);
        if (user.IsEnabled != enabled)
        {
            user.IsEnabled = enabled;
            // StaffUserStore revokes the disabled account's sessions in this transaction.
            EnsureUpdated(await users.UpdateAsync(user));
        }

        var role = (await users.GetRolesAsync(user)).SingleOrDefault();
        await tx.CommitAsync(ct);
        return ToStaffUser(user, role);
    }

    private async Task<ApplicationUser> GetForUpdateAsync(Guid id, CancellationToken ct) =>
        await db.LockStaffUserAsync(id, ct) ?? throw new NotFoundException("Staff user was not found.");

    private static StaffUser ToStaffUser(ApplicationUser user, string? role) =>
        new(user.Id, user.Email!, user.FullName, EffectiveRole(role), user.IsEnabled,
            user.MustChangePassword, AsUtc(user.LastLoginAtUtc));

    private static string? EffectiveRole(string? role) => StaffRoles.IsKnown(role) ? role : null;

    private static DateTime? AsUtc(DateTime? time) =>
        time is DateTime value ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : null;

    private static void EnsureCreated(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            throw new ConflictException(DuplicateEmail);

        throw new ValidationException(result.Errors.Select(error => error.Code switch
        {
            nameof(IdentityErrorDescriber.InvalidEmail) => new ValidationFailure("email", "Enter a valid email address."),
            _ when error.Code.StartsWith("Password", StringComparison.Ordinal) =>
                new ValidationFailure("initialPassword", error.Description),
            _ => throw new InvalidOperationException("Identity could not create the staff account.")
        }));
    }

    private static void EnsureUpdated(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Identity could not update the staff account.");
    }
}
