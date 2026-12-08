namespace MobiBoxLite.Application.Contracts;

public sealed record LoginRequest(string Email, string Password);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record StaffProfile(Guid Id, string Email, string FullName, string Role, bool MustChangePassword);
public sealed record AccessSession(string AccessToken, DateTimeOffset ExpiresAt, StaffProfile User);

// Only Access is the public response. The API delivers the refresh credential through its cookie.
public sealed class IssuedStaffSession(AccessSession access, string refreshToken, DateTimeOffset refreshExpiresAt)
{
    public AccessSession Access { get; } = access;
    [System.Text.Json.Serialization.JsonIgnore]
    public string RefreshToken { get; } = refreshToken;
    public DateTimeOffset RefreshExpiresAt { get; } = refreshExpiresAt;
}

public static class StaffRoles
{
    public const string Admin = "Admin";
    public const string Editor = "Editor";
    public const string Viewer = "Viewer";

    public static bool IsKnown(string? role) => role is Admin or Editor or Viewer;
}
