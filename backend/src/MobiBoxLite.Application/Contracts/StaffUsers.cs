namespace MobiBoxLite.Application.Contracts;

public sealed record CreateUserRequest(string? Email, string? FullName, string? InitialPassword, string? Role);
public sealed record UpdateUserRoleRequest(string? Role);
public sealed record UpdateUserStatusRequest(bool? IsEnabled);

public sealed record StaffUser(Guid Id, string Email, string FullName, string? Role, bool IsEnabled,
    bool MustChangePassword, DateTime? LastLoginAt);
