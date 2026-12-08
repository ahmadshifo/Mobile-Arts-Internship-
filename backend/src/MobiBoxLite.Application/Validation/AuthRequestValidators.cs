using FluentValidation;
using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Validation;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().MaximumLength(256).EmailAddress().OverridePropertyName("email");
        RuleFor(r => r.Password).NotEmpty().OverridePropertyName("password");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().OverridePropertyName("currentPassword");
        RuleFor(r => r.NewPassword).NotEmpty().NotEqual(r => r.CurrentPassword)
            .WithMessage("Choose a password different from the current password.").OverridePropertyName("newPassword");
    }
}
