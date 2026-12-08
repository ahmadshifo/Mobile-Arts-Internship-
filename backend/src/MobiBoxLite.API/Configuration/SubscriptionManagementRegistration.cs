using FluentValidation;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;
using MobiBoxLite.Application.Validation;

namespace MobiBoxLite.API.Configuration;

internal static class SubscriptionManagementRegistration
{
    public static IServiceCollection AddSubscriptionManagement(this IServiceCollection services)
    {
        services.AddScoped<IValidator<SubscriptionListQuery>, SubscriptionListQueryValidator>();
        services.AddScoped<IValidator<UnsubscribeRequest>, UnsubscribeRequestValidator>();
        services.AddScoped<ISubscriptionManager, SubscriptionManager>();
        return services;
    }
}
