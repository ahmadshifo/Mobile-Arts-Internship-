using System.Globalization;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;
using MobiBoxLite.Domain.Exceptions;

namespace MobiBoxLite.API.Configuration;

internal static class BillingRegistration
{
    public static IServiceCollection AddBilling(this IServiceCollection services, IWebHostEnvironment environment,
        IConfiguration configuration, bool runOnce, string? runAt)
    {
        services.AddScoped<BillingManager>();

        if (!environment.IsDevelopment())
        {
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IBillingAdapter, UnavailableBillingAdapter>();
            return services;
        }

        var configuredTime = runAt ?? configuration["Billing:DevelopmentUtcNow"];
        services.AddSingleton<TimeProvider>(configuredTime is null ? TimeProvider.System : CreateClock(configuredTime));
        services.AddSingleton<IBillingAdapter>(
            new DevelopmentBillingAdapter(configuration.GetValue<int>("Billing:DevelopmentDeclinedAttempts")));
        if (!runOnce && configuration.GetValue<bool>("Billing:RunAutomatically"))
            services.AddHostedService<BillingWorker>();

        return services;
    }

    private static TimeProvider CreateClock(string value)
    {
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utcNow))
            throw new InvalidOperationException("Use a valid UTC date and time for the development billing clock.");

        return new FixedClock(utcNow);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    // Development settlement is deterministic and has no side effects outside the ledger transaction.
    private sealed class DevelopmentBillingAdapter(int declinedAttempts) : IBillingAdapter
    {
        public BillingPaymentResult Pay(string operationKey, int operatorId, decimal amountUsd, bool isRetry) =>
            new("DEV-" + operationKey, declinedAttempts >= (isRetry ? 2 : 1) ? "low balance" : null);

        public string Refund(string operationKey, int operatorId, string originalReference, decimal amountUsd) =>
            "DEV-" + operationKey;
    }

    private sealed class UnavailableBillingAdapter : IBillingAdapter
    {
        public BillingPaymentResult Pay(string operationKey, int operatorId, decimal amountUsd, bool isRetry) =>
            throw new BillingUnavailableException();

        public string Refund(string operationKey, int operatorId, string originalReference, decimal amountUsd) =>
            throw new BillingUnavailableException();
    }
}
