using System.Buffers.Text;
using System.Data;
using System.Security.Cryptography;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Identity;

internal sealed class AuthService(MobiBoxDbContext db, UserManager<ApplicationUser> users, ITokenService tokens, StaffJwtSettings settings,
    IValidator<LoginRequest> loginValidator, IValidator<ChangePasswordRequest> changeValidator,
    [FromKeyedServices(AuthService.ClockKey)] TimeProvider clock) : IAuthService
{
    internal const string ClockKey = "StaffAuth";
    private static readonly ApplicationUser UnavailableUser = new() { FullName = string.Empty };
    private static readonly string UnavailableHash = new PasswordHasher<ApplicationUser>()
        .HashPassword(UnavailableUser, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public async Task<IssuedStaffSession?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        await loginValidator.ValidateAndThrowAsync(request, ct);
        var email = users.NormalizeEmail(request.Email.Trim());
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Lock before reading account state so simultaneous failures cannot lose an attempt.
        var user = await db.Users.FromSql($"SELECT * FROM AspNetUsers WHERE NormalizedEmail = {email} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (user is null || !user.IsEnabled || await users.IsLockedOutAsync(user))
        {
            users.PasswordHasher.VerifyHashedPassword(UnavailableUser, UnavailableHash, request.Password);
            return null;
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            EnsureUpdated(await users.AccessFailedAsync(user));
            await tx.CommitAsync(ct);
            return null;
        }

        var profile = await ReadProfileAsync(user);
        if (profile is null)
            return null;

        var now = clock.GetUtcNow();
        user.LastLoginAtUtc = now.UtcDateTime;
        EnsureUpdated(await users.ResetAccessFailedCountAsync(user));
        var session = IssueSession(profile, Guid.NewGuid(), 0, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return session;
    }

    public async Task<IssuedStaffSession?> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        var digest = ReadDigest(refreshToken);
        if (digest is null) return null;

        var predecessor = await db.StaffRefreshTokens.Where(t => t.TokenDigest == digest)
            .Select(t => new { t.Id, t.UserId, t.SessionId, t.Generation }).SingleOrDefaultAsync(ct);
        if (predecessor is null) return null;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var user = await db.LockStaffUserAsync(predecessor.UserId, ct);
        if (user is null || !user.IsEnabled) return null;
        var profile = await ReadProfileAsync(user);
        if (profile is null) return null;

        // Recheck expiry and consumption after acquiring the user lock. Only the winner creates a successor.
        var now = clock.GetUtcNow();
        var consumed = await db.StaffRefreshTokens.Where(t => t.Id == predecessor.Id && t.ConsumedAtUtc == null
                && t.RevokedAtUtc == null && t.ExpiresAtUtc > now.UtcDateTime)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.ConsumedAtUtc, now.UtcDateTime), ct);
        if (consumed != 1) return null;

        var session = IssueSession(profile, predecessor.SessionId, checked(predecessor.Generation + 1), now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return session;
    }

    public async Task LogoutAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.LockStaffUserAsync(userId, ct);
        await db.RevokeStaffSessionsAsync(userId, clock.GetUtcNow().UtcDateTime, ct, sessionId);
        await tx.CommitAsync(ct);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        await changeValidator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var user = await db.LockStaffUserAsync(userId, ct);
        if (user is null)
            throw new ValidationException([new ValidationFailure("currentPassword", "The current password is incorrect.")]);

        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded)
            throw new ValidationException(changed.Errors.Select(error => new ValidationFailure(
                error.Code == nameof(IdentityErrorDescriber.PasswordMismatch) ? "currentPassword" : "newPassword",
                error.Description)));

        user.MustChangePassword = false;
        await db.SaveChangesAsync(ct);
        await db.RevokeStaffSessionsAsync(userId, clock.GetUtcNow().UtcDateTime, ct);
        await tx.CommitAsync(ct);
    }

    private async Task<StaffProfile?> ReadProfileAsync(ApplicationUser user)
    {
        var roles = await users.GetRolesAsync(user);
        return roles.Count == 1 && StaffRoles.IsKnown(roles[0])
            ? new StaffProfile(user.Id, user.Email!, user.FullName, roles[0], user.MustChangePassword)
            : null;
    }

    private IssuedStaffSession IssueSession(StaffProfile profile, Guid sessionId, int generation, DateTimeOffset now)
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds());
        var expires = issuedAt + settings.RefreshLifetime;
        db.StaffRefreshTokens.Add(new StaffRefreshToken
        {
            UserId = profile.Id, SessionId = sessionId, Generation = generation,
            TokenDigest = SHA256.HashData(secret), IssuedAtUtc = issuedAt.UtcDateTime, ExpiresAtUtc = expires.UtcDateTime
        });
        return new IssuedStaffSession(tokens.IssueAccessToken(profile, sessionId, now), Base64Url.EncodeToString(secret), expires);
    }

    private static byte[]? ReadDigest(string? credential)
    {
        if (credential is not { Length: 43 }) return null;
        Span<byte> bytes = stackalloc byte[32];
        if (!Base64Url.TryDecodeFromChars(credential, bytes, out var length) || length != bytes.Length
            || Base64Url.EncodeToString(bytes) != credential) return null;
        return SHA256.HashData(bytes);
    }

    private static void EnsureUpdated(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Identity could not persist the sign-in state.");
    }
}
