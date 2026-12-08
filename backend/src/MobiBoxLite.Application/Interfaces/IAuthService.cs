using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface IAuthService
{
    Task<IssuedStaffSession?> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<IssuedStaffSession?> RefreshAsync(string? refreshToken, CancellationToken ct);
    Task LogoutAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct);
}
