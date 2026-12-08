namespace MobiBoxLite.Domain.Entities;

public sealed class Subscriber
{
    public int Id { get; init; }
    public required string PhoneE164 { get; set; }
    public string? MaskedPhone { get; set; }
    public DateTime? PhoneVerifiedAt { get; set; }
    public int? StarterSubscriberId { get; init; }
}
