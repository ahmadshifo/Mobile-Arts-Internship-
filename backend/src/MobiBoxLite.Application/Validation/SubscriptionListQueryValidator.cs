using FluentValidation;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Domain.Enums;

namespace MobiBoxLite.Application.Validation;

public sealed class SubscriptionListQueryValidator : AbstractValidator<SubscriptionListQuery>
{
    private static readonly IReadOnlyDictionary<string, SubscriptionStatus> Statuses =
        Enum.GetValues<SubscriptionStatus>().ToDictionary(status => status.ToString(), StringComparer.Ordinal);

    public SubscriptionListQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThan(0).WithMessage("Page must be at least 1.")
            .OverridePropertyName("page");
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100).WithMessage("Page size must be between 1 and 100.")
            .OverridePropertyName("pageSize");
        RuleFor(q => q.ServiceId).Must(id => id is null or > 0)
            .WithMessage("Service ID must be greater than 0.").OverridePropertyName("serviceId");
        RuleFor(q => q.Status).OneOf(Statuses)
            .When(q => !string.IsNullOrEmpty(q.Status)).OverridePropertyName("status");
        RuleFor(q => q.Phone).MaximumLength(64).OverridePropertyName("phone");
    }
}
