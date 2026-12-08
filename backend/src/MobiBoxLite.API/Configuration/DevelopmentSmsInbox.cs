using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;

namespace MobiBoxLite.API.Configuration;

internal sealed class DevelopmentSmsInbox(IDataProtectionProvider protection) : ICheckoutSms
{
    private ITimeLimitedDataProtector Protector(string phone) =>
        protection.CreateProtector("checkout.dev-sms.v1", phone).ToTimeLimitedDataProtector();

    // The encrypted inbox message commits in the same transaction as its matching verifier.
    public byte[] PrepareMessage(string phone, string code) =>
        Protector(phone).Protect(Encoding.ASCII.GetBytes(code), TimeSpan.FromMinutes(5));

    public string Read(string phone, byte[]? envelope)
    {
        const string missing = "No current development SMS for this number.";
        if (envelope is null) return missing;
        try { return "Development SMS: " + Encoding.ASCII.GetString(Protector(phone).Unprotect(envelope, out _)); }
        catch (CryptographicException)
        {
            return missing;
        }
    }
}

internal sealed class UnavailableCheckoutSms : ICheckoutSms
{
    public byte[] PrepareMessage(string phone, string code) =>
        throw new CheckoutException(503, "delivery_unavailable", "SMS delivery is unavailable.");
}
