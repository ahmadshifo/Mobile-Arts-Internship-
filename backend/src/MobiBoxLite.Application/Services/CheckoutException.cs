namespace MobiBoxLite.Application.Services;

public sealed class CheckoutException(int status, string code, string message, int? attempts = null, int? retryAfter = null)
    : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public int? AttemptsRemaining { get; } = attempts;
    public int? RetryAfter { get; } = retryAfter;
}
