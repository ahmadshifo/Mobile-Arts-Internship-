using Microsoft.AspNetCore.Identity;

namespace MobiBoxLite.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public required string FullName { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    public DateTime? LastLoginAtUtc { get; set; }
}
