using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface ICheckoutManager
{
    Task<CheckoutOffer> OfferAsync(int id, CancellationToken ct);
    Task<CheckoutSession> SessionAsync(byte[] session, CancellationToken ct);
    Task ResetAsync(byte[] session, CancellationToken ct);
    Task<PendingCheckout> StartAsync(byte[] session, Guid key, StartCheckout input, CancellationToken ct);
    Task<PendingCheckout> ResendAsync(byte[] session, CancellationToken ct);
    Task<VerifiedCheckout> VerifyAsync(byte[] session, Guid key, VerifyCheckout input, CancellationToken ct);
    Task<CheckoutReceipt> ReceiptAsync(byte[] session, CancellationToken ct);
}
