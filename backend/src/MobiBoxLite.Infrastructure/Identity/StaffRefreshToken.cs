namespace MobiBoxLite.Infrastructure.Identity;

public sealed class StaffRefreshToken
{
    public long Id { get; init; }
    public required Guid UserId { get; init; }
    public required Guid SessionId { get; init; }
    public required int Generation { get; init; }
    public required byte[] TokenDigest { get; init; }
    public required DateTime IssuedAtUtc { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
    public DateTime? ConsumedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
