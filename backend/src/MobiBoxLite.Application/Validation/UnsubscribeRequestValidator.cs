using FluentValidation;
using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Validation;

public sealed class UnsubscribeRequestValidator : AbstractValidator<UnsubscribeRequest>
{
    public UnsubscribeRequestValidator()
    {
        RuleFor(request => request.Reason)
            .Must(reason => reason is "Customer request" or "Operator request" or "Suspected fraud" or "Billing complaint")
            .WithMessage("Choose a cancellation reason.").OverridePropertyName("reason");

        RuleFor(request => request.RefundChargeId).Must(id => id is null or > 0)
            .WithMessage("Select a valid payment ID.").OverridePropertyName("refundChargeId");
    }
}
